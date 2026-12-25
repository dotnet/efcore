// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.TestModels.TransportationModel;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore;

public abstract class TableSplittingTestBase : NonSharedModelTestBase, IClassFixture<NonSharedFixture>
{
    protected TableSplittingTestBase(NonSharedFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        // TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    [Fact]
    public virtual async Task Can_query_shared()
    {
        await InitializeAsync(OnModelCreating);

        using var context = CreateContext();
        Assert.Equal(5, context.Set<Operator>().ToList().Count);
    }

    [Fact]
    public virtual async Task Can_query_shared_nonhierarchy()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Ignore<LicensedOperator>();
        });

        using var context = CreateContext();
        Assert.Equal(5, context.Set<Operator>().ToList().Count);
    }

    [Fact]
    public virtual async Task Can_query_shared_nonhierarchy_with_nonshared_dependent()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Ignore<LicensedOperator>();
            modelBuilder.Entity<OperatorDetails>().ToTable("OperatorDetails");
        });

        using var context = CreateContext();
        Assert.Equal(5, context.Set<Operator>().ToList().Count);
    }

    [Fact]
    public virtual async Task Can_query_shared_derived_hierarchy()
    {
        await InitializeAsync(OnModelCreating);

        using var context = CreateContext();
        Assert.Equal(2, context.Set<FuelTank>().ToList().Count);
    }

    [Fact]
    public virtual async Task Can_query_shared_derived_nonhierarchy()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Ignore<SolidFuelTank>();
        });

        using var context = CreateContext();
        Assert.Equal(2, context.Set<FuelTank>().ToList().Count);
    }

    [Fact]
    public virtual async Task Can_query_shared_derived_nonhierarchy_all_required()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Ignore<SolidFuelTank>();
            modelBuilder.Entity<FuelTank>(eb =>
            {
                eb.Property(t => t.Capacity).IsRequired();
                eb.Property(t => t.FuelType).IsRequired();
            });
        });

        using var context = CreateContext();
        Assert.Equal(2, context.Set<FuelTank>().ToList().Count);
    }

    [Fact]
    public virtual async Task Can_query_required_dependent_of_derived_type()
    {
        var contextFactory = await InitializeNonSharedTest<AnimalContext>(
            onModelCreating: modelBuilder =>
            {
                modelBuilder.Entity<Animal>();
                modelBuilder.Entity<Dog>();
                modelBuilder.Entity<Cat>(b =>
                {
                    b.HasOne(c => c.Profile).WithOne().HasForeignKey<CatProfile>(p => p.Id);
                    b.Navigation(c => c.Profile).IsRequired();
                });
                modelBuilder.Entity<CatProfile>().ToTable("Animals", t => t.Property(p => p.Note).HasColumnName("ProfileNote"));
            },
            shouldLogCategory: _ => true,
            seed: context =>
            {
                context.AddRange(
                    new Dog { Name = "Rex" },
                    new Cat { Name = "Tom", Profile = new CatProfile { Note = "cat" } });
                return context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var profiles = await context.Set<CatProfile>().ToListAsync();

        Assert.Equal("cat", Assert.Single(profiles).Note);

        // The column is read with its name in the table, and the raw SQL isn't filtered to the rows of the dependent
        var profilesFromSql = await context.Set<CatProfile>()
            .FromSqlRaw("SELECT Id, ProfileNote FROM Animals WHERE Discriminator = 'Cat'")
            .AsNoTracking()
            .ToListAsync();

        Assert.Equal("cat", Assert.Single(profilesFromSql).Note);
    }

    [Fact]
    public virtual async Task Can_query_required_dependent_of_derived_type_mapped_to_view()
    {
        var contextFactory = await InitializeNonSharedTest<AnimalContext>(
            onModelCreating: modelBuilder =>
            {
                modelBuilder.Entity<Animal>().ToTable("Animals").ToView("AnimalsView");
                modelBuilder.Entity<Dog>();
                modelBuilder.Entity<Cat>(b =>
                {
                    b.HasOne(c => c.Profile).WithOne().HasForeignKey<CatProfile>(p => p.Id);
                    b.Navigation(c => c.Profile).IsRequired();
                });
                modelBuilder.Entity<CatProfile>().ToTable("Animals").ToView("AnimalsView");
            },
            shouldLogCategory: _ => true,
            seed: async context =>
            {
                var helper = context.GetService<ISqlGenerationHelper>();
                await context.Database.ExecuteSqlRawAsync(
                    $"CREATE VIEW {helper.DelimitIdentifier("AnimalsView")} AS SELECT * FROM {helper.DelimitIdentifier("Animals")}");
                context.AddRange(
                    new Dog { Name = "Rex" },
                    new Cat { Name = "Tom", Profile = new CatProfile { Note = "cat" } });
                await context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var profiles = await context.Set<CatProfile>().ToListAsync();

        Assert.Equal("cat", Assert.Single(profiles).Note);
    }

    [Fact]
    public virtual async Task Can_query_required_dependent_of_required_dependent_of_derived_type()
    {
        var contextFactory = await InitializeNonSharedTest<AnimalContext>(
            onModelCreating: modelBuilder =>
            {
                modelBuilder.Entity<Animal>();
                modelBuilder.Entity<Dog>();
                modelBuilder.Entity<Lion>(b =>
                {
                    b.HasOne(c => c.Profile).WithOne().HasForeignKey<LionProfile>(p => p.Id);
                    b.Navigation(c => c.Profile).IsRequired();
                });
                modelBuilder.Entity<LionProfile>(b =>
                {
                    b.ToTable("Animals");
                    b.HasOne(c => c.Details).WithOne().HasForeignKey<LionProfileDetails>(p => p.Id);
                    b.Navigation(c => c.Details).IsRequired();
                });
                modelBuilder.Entity<LionProfileDetails>().ToTable("Animals");
            },
            shouldLogCategory: _ => true,
            seed: context =>
            {
                context.AddRange(
                    new Dog { Name = "Rex" },
                    new Lion
                    {
                        Name = "Leo", Profile = new LionProfile { Note = "lion", Details = new LionProfileDetails { Text = "details" } }
                    });
                return context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var details = await context.Set<LionProfileDetails>().ToListAsync();

        Assert.Equal("details", Assert.Single(details).Text);
    }

    [Fact]
    public virtual async Task Can_query_required_dependent_of_base_type_that_is_also_dependent_of_derived_type()
    {
        var contextFactory = await InitializeNonSharedTest<PetContext>(
            onModelCreating: modelBuilder =>
            {
                modelBuilder.Entity<Pet>(b =>
                {
                    b.HasOne(c => c.Profile).WithOne().HasForeignKey<PetProfile>(p => p.Id);
                    b.Navigation(c => c.Profile).IsRequired();
                });
                modelBuilder.Entity<Puppy>();
                modelBuilder.Entity<Kitten>().HasOne<PetProfile>().WithOne().HasForeignKey<PetProfile>(p => p.Id);
                modelBuilder.Entity<PetProfile>().ToTable("Pets");
            },
            shouldLogCategory: _ => true,
            seed: context =>
            {
                context.AddRange(
                    new Puppy { Name = "Rex", Profile = new PetProfile { Note = "puppy" } },
                    new Kitten { Name = "Tom", Profile = new PetProfile { Note = "kitten" } });
                return context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var profiles = await context.Set<PetProfile>().ToListAsync();

        Assert.Equal(["kitten", "puppy"], profiles.Select(p => p.Note).Order());
    }

    [Fact]
    public virtual Task Can_use_with_redundant_relationships()
        => Test_roundtrip(OnModelCreating);

    [Fact]
    public virtual Task Can_use_with_chained_relationships()
        => Test_roundtrip(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Entity<FuelTank>(eb => eb.Ignore(e => e.Vehicle));
        });

    [Fact]
    public virtual Task Can_use_with_fanned_relationships()
        => Test_roundtrip(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Entity<CombustionEngine>().HasOne(e => e.FuelTank).WithOne().HasForeignKey<FuelTank>(e => e.VehicleName);
            modelBuilder.Entity<FuelTank>(eb => eb.Ignore(e => e.Engine));
        });

    [Fact]
    public virtual async Task Can_share_required_columns()
    {
        await InitializeAsync(
            modelBuilder =>
            {
                OnModelCreating(modelBuilder);
                modelBuilder.Entity<Vehicle>(vb => vb.Property(v => v.SeatingCapacity).HasColumnName("SeatingCapacity"));
                modelBuilder.Entity<Engine>(cb => cb.Property<int>("SeatingCapacity").HasColumnName("SeatingCapacity"));
                modelBuilder.Entity<CombustionEngine>().HasOne(e => e.FuelTank).WithOne().HasForeignKey<FuelTank>(e => e.VehicleName);
                modelBuilder.Entity<FuelTank>().Ignore(f => f.Engine);
            }, seed: false);

        using (var context = CreateContext())
        {
            var scooterEntry = await context.AddAsync(
                new PoweredVehicle
                {
                    Name = "Electric scooter",
                    SeatingCapacity = 1,
                    Engine = new Engine(),
                    Operator = new Operator { Name = "Kai Saunders" }
                });

            scooterEntry.Reference(v => v.Engine).TargetEntry!.Property<int>("SeatingCapacity").CurrentValue = 1;

            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Electric scooter");

            Assert.Equal(scooter.SeatingCapacity, context.Entry(scooter.Engine!).Property<int>("SeatingCapacity").CurrentValue);
        }
    }

    [Fact(Skip = "Issue #35613")]
    public virtual async Task Can_share_required_columns_with_complex_types()
    {
        await InitializeAsync(
            modelBuilder =>
            {
                OnModelCreatingComplex(modelBuilder);
                modelBuilder.Entity<Vehicle>(vb => vb.Property(v => v.SeatingCapacity).HasColumnName("SeatingCapacity"));

                modelBuilder.Entity<CombustionEngine>(vb => vb.ComplexProperty(
                    v => v.FuelTank, eb => eb.Property<int>("SeatingCapacity").HasColumnName("SeatingCapacity")));
            }, seed: false);

        using (var context = CreateContext())
        {
            var scooterEntry = await context.AddAsync(
                new PoweredVehicle
                {
                    Name = "Gas scooter",
                    SeatingCapacity = 1,
                    Engine = new IntermittentCombustionEngine { FuelTank = new FuelTank { Capacity = 5 } },
                    Operator = new Operator { Name = "Dante Hutchinson", Details = new OperatorDetails() }
                });

            context.SaveChanges();

            Assert.Equal(
                scooterEntry.Entity.SeatingCapacity,
                scooterEntry.Reference(v => (IntermittentCombustionEngine)v.Engine!).TargetEntry!
                    .ComplexProperty(v => v.FuelTank).Property<int>("SeatingCapacity").CurrentValue);
        }

        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Gas scooter");

            Assert.Equal(
                scooter.SeatingCapacity, context.Entry(scooter).Reference(v => (IntermittentCombustionEngine)v.Engine!).TargetEntry!
                    .ComplexProperty(v => v.FuelTank).Property<int>("SeatingCapacity").CurrentValue);
        }
    }

    [Fact]
    public virtual async Task Can_use_optional_dependents_with_shared_concurrency_tokens()
    {
        await InitializeAsync(
            modelBuilder =>
            {
                OnModelCreating(modelBuilder);
                modelBuilder.Entity<Vehicle>(vb
                    => vb.Property(v => v.SeatingCapacity).HasColumnName("SeatingCapacity").IsConcurrencyToken());
                modelBuilder.Entity<Engine>(cb
                    => cb.Property<int>("SeatingCapacity").HasColumnName("SeatingCapacity").IsConcurrencyToken());
                modelBuilder.Entity<CombustionEngine>().HasOne(e => e.FuelTank).WithOne().HasForeignKey<FuelTank>(e => e.VehicleName);
                modelBuilder.Entity<FuelTank>().Ignore(f => f.Engine);
            }, seed: false);

        using (var context = CreateContext())
        {
            var scooterEntry = await context.AddAsync(
                new PoweredVehicle
                {
                    Name = "Electric scooter",
                    SeatingCapacity = 1,
                    Operator = new Operator { Name = "Kai Saunders" }
                });

            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Electric scooter");

            Assert.Equal(1, scooter.SeatingCapacity);

            scooter.Engine = new Engine();

            var engineCapacityEntry = context.Entry(scooter.Engine).Property<int>("SeatingCapacity");

            Assert.Equal(0, engineCapacityEntry.OriginalValue);

            context.SaveChanges();

            Assert.Equal(0, scooter.SeatingCapacity);
            Assert.Equal(0, engineCapacityEntry.OriginalValue);
            Assert.Equal(0, engineCapacityEntry.CurrentValue);
        }

        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Electric scooter");

            Assert.Equal(scooter.SeatingCapacity, context.Entry(scooter.Engine!).Property<int>("SeatingCapacity").CurrentValue);

            scooter.SeatingCapacity = 2;
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Electric scooter");

            Assert.Equal(2, scooter.SeatingCapacity);
            Assert.Equal(2, context.Entry(scooter.Engine!).Property<int>("SeatingCapacity").CurrentValue);
        }
    }

    [Fact(Skip = "Issue #35613")]
    public virtual async Task Can_use_optional_dependents_with_shared_concurrency_tokens_with_complex_types()
    {
        await InitializeAsync(
            modelBuilder =>
            {
                OnModelCreatingComplex(modelBuilder);
                modelBuilder.Entity<Vehicle>(vb
                    => vb.Property(v => v.SeatingCapacity).HasColumnName("SeatingCapacity").IsConcurrencyToken());
                modelBuilder.Entity<CombustionEngine>(vb => vb.ComplexProperty(
                    v => v.FuelTank, eb =>
                    {
                        eb.IsRequired(false);
                        eb.Property<int>("SeatingCapacity").HasColumnName("SeatingCapacity").IsConcurrencyToken();
                    }));
            }, seed: false);

        using (var context = CreateContext())
        {
            var scooterEntry = await context.AddAsync(
                new PoweredVehicle
                {
                    Name = "Gas scooter",
                    SeatingCapacity = 1,
                    Engine = new IntermittentCombustionEngine { FuelTank = new FuelTank { Capacity = 5 } },
                    Operator = new Operator { Name = "Dante Hutchinson", Details = new OperatorDetails() }
                });

            context.SaveChanges();
        }

        // Requires query support for shadow properties in complex types #35613
        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Gas scooter");

            Assert.Equal(1, scooter.SeatingCapacity);

            scooter.Engine = new IntermittentCombustionEngine { FuelTank = new FuelTank { Capacity = 5 } };

            var seatingCapacityEntry = context.Entry(scooter).Reference(v => (IntermittentCombustionEngine)v.Engine!).TargetEntry!
                .ComplexProperty(v => v.FuelTank).Property<int>("SeatingCapacity");

            Assert.Equal(0, seatingCapacityEntry.OriginalValue);

            context.SaveChanges();

            Assert.Equal(0, scooter.SeatingCapacity);
            Assert.Equal(0, seatingCapacityEntry.OriginalValue);
            Assert.Equal(0, seatingCapacityEntry.CurrentValue);
        }

        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Gas scooter");

            Assert.Equal(
                scooter.SeatingCapacity, context.Entry(scooter).Reference(v => (IntermittentCombustionEngine)v.Engine!).TargetEntry!
                    .ComplexProperty(v => v.FuelTank).Property<int>("SeatingCapacity").CurrentValue);

            scooter.SeatingCapacity = 2;
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var scooter = context.Set<PoweredVehicle>().Include(v => v.Engine).Single(v => v.Name == "Gas scooter");

            Assert.Equal(2, scooter.SeatingCapacity);
            Assert.Equal(
                2, context.Entry(scooter).Reference(v => (IntermittentCombustionEngine)v.Engine!).TargetEntry!
                    .ComplexProperty(v => v.FuelTank).Property<int>("SeatingCapacity").CurrentValue);
        }
    }

    [Fact]
    public virtual async Task Can_add_optional_dependent_with_concurrency_token()
    {
        var contextFactory = await InitializeNonSharedTest<ContextConcurrencyTokenDependent>(
            seed: context =>
            {
                context.AddRange(
                    new Document { Id = 1, Name = "First" },
                    new Document { Id = 2, Name = "Second" });

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var document = await context.Documents.Include(d => d.Signature).SingleAsync(d => d.Id == 1);

            Assert.Null(document.Signature);

            document.Signature = new DocumentSignature { Hash = "hash-1", Data = [1, 2, 3] };

            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var document = await context.Documents.Include(d => d.Signature).SingleAsync(d => d.Id == 1);

            Assert.Equal("hash-1", document.Signature!.Hash);
            Assert.Equal([1, 2, 3], document.Signature.Data);

            document.Signature.Hash = "hash-2";

            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var document = await context.Documents.Include(d => d.Signature).SingleAsync(d => d.Id == 2);

            using (var otherContext = contextFactory.CreateDbContext())
            {
                var otherDocument = await otherContext.Documents.Include(d => d.Signature).SingleAsync(d => d.Id == 2);
                otherDocument.Signature = new DocumentSignature { Hash = "hash-3" };

                await otherContext.SaveChangesAsync();
            }

            document.Signature = new DocumentSignature { Hash = "hash-4" };

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());

            // The dependent is in the row now, so it's saved as an update of the stored values
            var signatureEntry = context.Entry(document.Signature);
            signatureEntry.State = EntityState.Modified;
            signatureEntry.OriginalValues.SetValues((await signatureEntry.GetDatabaseValuesAsync())!);

            Assert.Equal("hash-3", signatureEntry.Property(s => s.Hash).OriginalValue);

            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var documents = await context.Documents.Include(d => d.Signature).OrderBy(d => d.Id).ToListAsync();

            Assert.Equal("hash-2", documents[0].Signature!.Hash);
            Assert.Equal("hash-4", documents[1].Signature!.Hash);
        }
    }

    [Fact]
    public virtual async Task Can_add_optional_dependent_with_shared_concurrency_token_without_principal()
    {
        var contextFactory = await InitializeNonSharedTest<ContextSharedConcurrencyTokenDependent>(
            seed: context =>
            {
                var document = new Document { Id = 1, Name = "First" };
                context.Add(document);
                context.Entry(document).Property("Hash").CurrentValue = "hash-1";

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            context.Add(new DocumentSignature { Id = 1, Hash = "stale", Data = [1, 2, 3] });

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());
        }

        using (var context = contextFactory.CreateDbContext())
        {
            context.Add(new DocumentSignature { Id = 1, Hash = "hash-1", Data = [1, 2, 3] });

            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var document = await context.Documents.Include(d => d.Signature).SingleAsync();

            Assert.Equal("hash-1", document.Signature!.Hash);
            Assert.Equal([1, 2, 3], document.Signature.Data);
        }
    }

    protected async Task Test_roundtrip(Action<ModelBuilder> onModelCreating)
    {
        await InitializeAsync(onModelCreating);

        using var context = CreateContext();
        context.AssertSeeded();
    }

    [Fact]
    public virtual async Task Can_manipulate_entities_sharing_row_independently()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Entity<CombustionEngine>().HasOne(e => e.FuelTank).WithOne().HasForeignKey<FuelTank>(e => e.VehicleName);
            modelBuilder.Entity<FuelTank>(eb => eb.Ignore(e => e.Engine));
        });

        PoweredVehicle streetcar;
        using (var context = CreateContext())
        {
            streetcar = context.Set<PoweredVehicle>().Include(v => v.Engine)
                .Single(v => v.Name == "1984 California Car");

            Assert.Null(streetcar.Engine);

            streetcar.Engine = new Engine { Description = "Streetcar engine" };

            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var streetcarFromStore = context.Set<PoweredVehicle>().Include(v => v.Engine).AsNoTracking()
                .Single(v => v.Name == "1984 California Car");

            Assert.Equal("Streetcar engine", streetcarFromStore.Engine!.Description);

            streetcarFromStore.Engine.Description = "Line";

            context.Update(streetcarFromStore);
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var streetcarFromStore = context.Set<PoweredVehicle>().Include(v => v.Engine)
                .Single(v => v.Name == "1984 California Car");

            Assert.Equal("Line", streetcarFromStore.Engine!.Description);

            streetcarFromStore.SeatingCapacity = 40;
            streetcarFromStore.Engine.Description = "Streetcar engine";

            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var streetcarFromStore = context.Set<PoweredVehicle>().Include(v => v.Engine).AsNoTracking()
                .Single(v => v.Name == "1984 California Car");

            Assert.Equal(40, streetcarFromStore.SeatingCapacity);
            Assert.Equal("Streetcar engine", streetcarFromStore.Engine!.Description);

            context.Remove(streetcarFromStore.Engine);

            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var streetcarFromStore = context.Set<PoweredVehicle>().AsNoTracking()
                .Include(v => v.Engine).Include(v => v.Operator)
                .Single(v => v.Name == "1984 California Car");

            Assert.Null(streetcarFromStore.Engine);

            context.Remove(streetcarFromStore);

            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            Assert.Null(context.Set<PoweredVehicle>().AsNoTracking().SingleOrDefault(v => v.Name == "1984 California Car"));
            Assert.Null(context.Set<Engine>().AsNoTracking().SingleOrDefault(e => e.VehicleName == "1984 California Car"));
        }
    }

    [Fact]
    public virtual async Task Can_update_just_dependents()
    {
        await InitializeAsync(OnModelCreating);

        Operator firstOperator;
        Engine firstEngine;
        using (var context = CreateContext())
        {
            firstOperator = context.Set<Operator>().OrderBy(o => o.VehicleName).First();
            firstOperator.Name += "1";
            firstEngine = context.Set<Engine>().OrderBy(o => o.VehicleName).First();
            firstEngine.Description += "1";

            context.SaveChanges();

            Assert.Empty(context.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged));
        }

        using (var context = CreateContext())
        {
            Assert.Equal(firstOperator.Name, context.Set<Operator>().OrderBy(o => o.VehicleName).First().Name);
            Assert.Equal(firstEngine.Description, context.Set<Engine>().OrderBy(o => o.VehicleName).First().Description);
        }
    }

    [Fact]
    public virtual async Task Can_insert_dependent_with_just_one_parent()
    {
        await InitializeAsync(OnModelCreating);

        using (var context = CreateContext())
        {
            await context.AddAsync(
                new PoweredVehicle
                {
                    Name = "Fuel transport",
                    SeatingCapacity = 1,
                    Operator = new LicensedOperator { Name = "Jack Jackson", LicenseType = "Class A CDC" }
                });
            await context.AddAsync(
                new FuelTank
                {
                    Capacity = 10000_1,
                    FuelType = "Gas",
                    VehicleName = "Fuel transport"
                });

            context.SaveChanges();

            var savedEntries = context.ChangeTracker.Entries().ToList();
            Assert.Equal(3, savedEntries.Count);
            Assert.All(savedEntries, e => Assert.Equal(EntityState.Unchanged, e.State));
        }

        using (var context = CreateContext())
        {
            var transport = context.Vehicles.Include(v => v.Operator)
                .Single(v => v.Name == "Fuel transport");
            var tank = context.Set<FuelTank>().Include(v => v.Vehicle)
                .Single(v => v.VehicleName == "Fuel transport");
            Assert.NotNull(transport.Operator.Name);
            Assert.Null(tank.Engine);
            Assert.Same(transport, tank.Vehicle);
        }
    }

    [Fact]
    public virtual async Task Can_change_dependent_instance_non_derived()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Entity<Engine>().ToTable("Engines");
            modelBuilder.Entity<FuelTank>(eb =>
            {
                eb.ToTable("FuelTanks");
                eb.HasOne(e => e.Engine)
                    .WithOne(e => e.FuelTank)
                    .HasForeignKey<FuelTank>(e => e.VehicleName)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Ignore<SolidFuelTank>();
            modelBuilder.Ignore<SolidRocket>();
        });

        using (var context = CreateContext())
        {
            var bike = context.Vehicles.Include(v => v.Operator).Single(v => v.Name == "Trek Pro Fit Madone 6 Series");

            bike.Operator = new Operator { Name = "Chris Horner" };

            context.ChangeTracker.DetectChanges();

            bike.Operator = new LicensedOperator { Name = "repairman", LicenseType = "Repair" };

            TestSqlLoggerFactory.Clear();
            context.SaveChanges();

            Assert.Empty(context.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged));
        }

        using (var context = CreateContext())
        {
            var bike = context.Vehicles.Include(v => v.Operator).Single(v => v.Name == "Trek Pro Fit Madone 6 Series");
            Assert.Equal("repairman", bike.Operator.Name);
            Assert.Equal("Repair", ((LicensedOperator)bike.Operator).LicenseType);
        }
    }

    [Fact]
    public virtual async Task Can_change_principal_instance_non_derived()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Entity<Engine>().ToTable("Engines");
            modelBuilder.Entity<FuelTank>(eb =>
            {
                eb.ToTable("FuelTanks");
                eb.HasOne(e => e.Engine)
                    .WithOne(e => e.FuelTank)
                    .HasForeignKey<FuelTank>(e => e.VehicleName)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Ignore<SolidFuelTank>();
            modelBuilder.Ignore<SolidRocket>();
        });

        using (var context = CreateContext())
        {
            var bike = context.Vehicles.Single(v => v.Name == "Trek Pro Fit Madone 6 Series");

            var newBike = new Vehicle
            {
                Name = "Trek Pro Fit Madone 6 Series",
                Operator = bike.Operator,
                SeatingCapacity = 2
            };

            context.Remove(bike);
            await context.AddAsync(newBike);

            TestSqlLoggerFactory.Clear();
            context.SaveChanges();

            Assert.Empty(context.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged));
        }

        using (var context = CreateContext())
        {
            var bike = context.Vehicles.Include(v => v.Operator).Single(v => v.Name == "Trek Pro Fit Madone 6 Series");

            Assert.Equal(2, bike.SeatingCapacity);
            Assert.NotNull(bike.Operator);
        }
    }

    [Fact]
    public virtual async Task Can_change_principal_and_dependent_instance_non_derived()
    {
        await InitializeAsync(modelBuilder =>
        {
            OnModelCreating(modelBuilder);
            modelBuilder.Entity<Engine>().ToTable("Engines");
            modelBuilder.Entity<FuelTank>(eb =>
            {
                eb.ToTable("FuelTanks");
                eb.HasOne(e => e.Engine)
                    .WithOne(e => e.FuelTank)
                    .HasForeignKey<FuelTank>(e => e.VehicleName)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Ignore<SolidFuelTank>();
            modelBuilder.Ignore<SolidRocket>();
        });

        using (var context = CreateContext())
        {
            var bike = context.Vehicles.Include(v => v.Operator).Single(v => v.Name == "Trek Pro Fit Madone 6 Series");

            var newBike = new Vehicle
            {
                Name = "Trek Pro Fit Madone 6 Series",
                Operator = new LicensedOperator { Name = "repairman", LicenseType = "Repair" },
                SeatingCapacity = 2
            };

            context.Remove(bike);
            await context.AddAsync(newBike);

            TestSqlLoggerFactory.Clear();
            context.SaveChanges();

            Assert.Empty(context.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged));
        }

        using (var context = CreateContext())
        {
            var bike = context.Vehicles.Include(v => v.Operator).Single(v => v.Name == "Trek Pro Fit Madone 6 Series");
            Assert.Equal(2, bike.SeatingCapacity);
            Assert.Equal("repairman", bike.Operator.Name);
            Assert.Equal("Repair", ((LicensedOperator)bike.Operator).LicenseType);
        }
    }

    [Fact]
    public virtual async Task Optional_dependent_materialized_when_no_properties()
    {
        await InitializeAsync(OnModelCreating);

        using var context = CreateContext();
        var vehicle = context.Set<Vehicle>()
            .Where(e => e.Name == "AIM-9M Sidewinder")
            .OrderBy(e => e.Name)
            .Include(e => e.Operator!.Details).First();
        Assert.Equal(0, vehicle.SeatingCapacity);
        Assert.Equal("Heat-seeking", vehicle.Operator!.Details!.Type);
        Assert.Null(vehicle.Operator.Name);
    }

    [Fact]
    public virtual async Task Warn_when_save_optional_dependent_with_null_values_sensitive()
    {
        await InitializeSharedAsync(OnSharedModelCreating);

        var meterReading = new MeterReading { MeterReadingDetails = new MeterReadingDetail() };

        using var context = CreateSharedContext();
        await context.AddAsync(meterReading);

        context.SaveChanges();

        var expected = RelationalResources
            .LogOptionalDependentWithAllNullPropertiesSensitive(new TestLogger<TestRelationalLoggingDefinitions>())
            .GenerateMessage(nameof(MeterReadingDetail), "{Id: -2147482647}");

        var log = TestSqlLoggerFactory.Log.Single(l => l.Level == LogLevel.Warning);

        Assert.Equal(expected, log.Message);
    }

    [Fact]
    public virtual async Task Warn_when_save_optional_dependent_with_null_values()
    {
        await InitializeSharedAsync(OnSharedModelCreating, sensitiveLogEnabled: false);

        var meterReading = new MeterReading { MeterReadingDetails = new MeterReadingDetail() };

        using var context = CreateSharedContext();
        await context.AddAsync(meterReading);

        TestSqlLoggerFactory.Clear();

        context.SaveChanges();

        var expected = RelationalResources.LogOptionalDependentWithAllNullProperties(new TestLogger<TestRelationalLoggingDefinitions>())
            .GenerateMessage(nameof(MeterReadingDetail));

        var log = TestSqlLoggerFactory.Log.Single(l => l.Level == LogLevel.Warning);

        Assert.Equal(expected, log.Message);

        TestSqlLoggerFactory.Clear();

        meterReading.MeterReadingDetails = new MeterReadingDetail { CurrentRead = "100" };

        context.SaveChanges();

        Assert.Empty(TestSqlLoggerFactory.Log.Where(l => l.Level == LogLevel.Warning));

        meterReading.MeterReadingDetails = new MeterReadingDetail();

        context.SaveChanges();

        log = TestSqlLoggerFactory.Log.Single(l => l.Level == LogLevel.Warning);

        Assert.Equal(expected, log.Message);
    }

    [Fact]
    public virtual async Task No_warn_when_save_optional_dependent_at_least_one_none_null()
    {
        await InitializeSharedAsync(OnSharedModelCreating, sensitiveLogEnabled: false);

        using var context = CreateSharedContext();

        var meterReading = new MeterReading { MeterReadingDetails = new MeterReadingDetail { CurrentRead = "100" } };

        await context.AddAsync(meterReading);

        TestSqlLoggerFactory.Clear();

        context.SaveChanges();

        meterReading.MeterReadingDetails = new MeterReadingDetail { CurrentRead = "100" };

        context.SaveChanges();

        Assert.Empty(TestSqlLoggerFactory.Log.Where(l => l.Level == LogLevel.Warning));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task ExecuteDelete_throws_for_table_sharing(bool async)
    {
        await InitializeAsync(OnModelCreating);

        await TestHelpers.ExecuteWithStrategyInTransactionAsync(
            CreateContext,
            UseTransaction,
            async context =>
            {
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                {
                    if (async)
                    {
                        await context.Set<Vehicle>().ExecuteDeleteAsync();
                    }
                    else
                    {
                        context.Set<Vehicle>().ExecuteDelete();
                    }
                });

                Assert.StartsWith(CoreStrings.NonQueryTranslationFailed("")[0..^1], exception.Message);
                var innerException = Assert.IsType<InvalidOperationException>(exception.InnerException);
                Assert.StartsWith(RelationalStrings.ExecuteDeleteOnTableSplitting("Vehicles"), innerException.Message);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task ExecuteUpdate_works_for_table_sharing(bool async)
    {
        await InitializeAsync(OnModelCreating);

        await TestHelpers.ExecuteWithStrategyInTransactionAsync(
            CreateContext,
            UseTransaction,
            async context =>
            {
                if (async)
                {
                    await context.Set<Vehicle>().ExecuteUpdateAsync(s => s.SetProperty(e => e.SeatingCapacity, 1));
                }
                else
                {
                    context.Set<Vehicle>().ExecuteUpdate(s => s.SetProperty(e => e.SeatingCapacity, 1));
                }
            }, async context => Assert.True(
                async
                    ? await context.Set<Vehicle>().AllAsync(e => e.SeatingCapacity == 1)
                    : context.Set<Vehicle>().All(e => e.SeatingCapacity == 1)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Optional_dependent_without_required_property(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context29196>(
            onConfiguring: e => e.ConfigureWarnings(w => w.Log(RelationalEventId.OptionalDependentWithoutIdentifyingPropertyWarning)));

        using var context = contextFactory.CreateDbContext();
        var query = context.DetailedOrders.Where(o => o.Status == OrderStatus.Pending);

        var result = async
            ? await query.ToListAsync()
            : query.ToList();
    }

    [Fact]
    public virtual async Task Can_remove_optional_dependent_with_json_complex_property()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonComplexDependent>(
            seed: context =>
            {
                context.AddRange(
                    new Car
                    {
                        Id = 1,
                        Name = "Car1",
                        Details = new CarDetails
                        {
                            Id = 1,
                            Color = "Red",
                            Specs = new CarSpecs { Doors = 4 }
                        }
                    },
                    new Car { Id = 2, Name = "Car2" });

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync(c => c.Id == 1);
            context.Remove(car.Details!);

            TestSqlLoggerFactory.Clear();
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var specs = await context.Cars.OrderBy(c => c.Id).Select(c => (CarSpecs?)c.Details!.Specs).ToListAsync();

            Assert.All(specs, Assert.Null);
        }
    }

    [Fact]
    public virtual async Task Can_remove_optional_TPT_dependent_with_json_complex_properties()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonComplexTptDependent>(
            seed: context =>
            {
                context.AddRange(
                    new Car
                    {
                        Id = 1,
                        Name = "Car1",
                        Details = new SportsCarDetails
                        {
                            Id = 1,
                            Color = "Red",
                            Specs = new CarSpecs { Doors = 2 },
                            Extras = new CarSpecs { Doors = 4 }
                        }
                    },
                    new Car { Id = 2, Name = "Car2" });

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync(c => c.Id == 1);
            context.Remove(car.Details!);

            TestSqlLoggerFactory.Clear();
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var cars = await context.Cars.Include(c => c.Details).OrderBy(c => c.Id).ToListAsync();

            Assert.Equal(2, cars.Count);
            Assert.All(cars, c => Assert.Null(c.Details));
        }
    }

    [Fact]
    public virtual async Task Can_query_optional_dependent_with_only_json_complex_property()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonOnlyComplexDependent>(
            seed: context =>
            {
                context.AddRange(
                    new Bike
                    {
                        Id = 1,
                        Name = "Bike1",
                        Details = new BikeDetails { Id = 1, Specs = new CarSpecs { Doors = 0 } }
                    },
                    new Bike { Id = 2, Name = "Bike2" });

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            TestSqlLoggerFactory.Clear();

            var bikes = await context.Bikes.Include(b => b.Details).OrderBy(b => b.Id).ToListAsync();
            Assert.Equal(0, bikes[0].Details!.Specs.Doors);
            Assert.Null(bikes[1].Details);

            Assert.Equal(1, (await context.Set<BikeDetails>().SingleAsync()).Id);
            Assert.Equal(2, (await context.Bikes.SingleAsync(b => b.Details == null)).Id);
            Assert.Equal(1, (await context.Bikes.SingleAsync(b => b.Details != null)).Id);

            context.Remove(bikes[0].Details!);
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var bikes = await context.Bikes.Include(b => b.Details).ToListAsync();

            Assert.Equal(2, bikes.Count);
            Assert.All(bikes, b => Assert.Null(b.Details));
        }
    }

    [Fact]
    public virtual async Task Can_replace_dependent_with_sibling_type_sharing_json_column()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonSiblingDependents>(
            seed: context =>
            {
                context.Add(
                    new Car
                    {
                        Id = 1,
                        Name = "Car1",
                        Details = new SportsCarDetails
                        {
                            Id = 1,
                            Color = "Red",
                            Specs = new CarSpecs { Doors = 2 },
                            Extras = new CarSpecs { Doors = 1 }
                        }
                    });

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync();
            context.Remove(car.Details!);
            car.Details = new FamilyCarDetails
            {
                Id = 1,
                Color = "Blue",
                Specs = new CarSpecs { Doors = 5 },
                Extras = new CarSpecs { Doors = 7 }
            };

            TestSqlLoggerFactory.Clear();
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var details = Assert.IsType<FamilyCarDetails>((await context.Cars.Include(c => c.Details).SingleAsync()).Details);

            Assert.Equal(5, details.Specs.Doors);
            Assert.Equal(7, details.Extras.Doors);
        }
    }

    [Fact]
    public virtual async Task Can_replace_dependent_with_sibling_type_using_different_json_column()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonDistinctSiblingDependents>(
            seed: SeedSportsCar);

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync();
            context.Remove(car.Details!);
            car.Details = new FamilyCarDetails
            {
                Id = 1,
                Color = "Blue",
                Specs = new CarSpecs { Doors = 5 },
                Extras = new CarSpecs { Doors = 60 }
            };

            TestSqlLoggerFactory.Clear();
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            Assert.Null(await context.Database.SqlQueryRaw<string?>("SELECT SportsExtras AS Value FROM Cars").SingleAsync());

            var details = Assert.IsType<FamilyCarDetails>((await context.Cars.Include(c => c.Details).SingleAsync()).Details);
            Assert.Equal(60, details.Extras.Doors);
        }
    }

    [Fact]
    public virtual async Task Can_replace_dependent_with_base_type_without_json_column()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonDistinctSiblingDependents>(
            seed: SeedSportsCar);

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync();
            context.Remove(car.Details!);
            car.Details = new CarDetails
            {
                Id = 1,
                Color = "Blue",
                Specs = new CarSpecs { Doors = 5 }
            };

            TestSqlLoggerFactory.Clear();
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            Assert.Null(await context.Database.SqlQueryRaw<string?>("SELECT SportsExtras AS Value FROM Cars").SingleAsync());

            var details = (await context.Cars.Include(c => c.Details).SingleAsync()).Details;
            Assert.Equal(typeof(CarDetails), details!.GetType());
            Assert.Equal(5, details.Specs.Doors);
        }
    }

    [Fact]
    public virtual async Task Can_replace_dependent_with_base_type_without_any_json_column()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonOnlyDerivedDependent>(
            seed: SeedSportsCar);

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync();
            context.Remove(car.Details!);
            car.Details = new CarDetails { Id = 1, Color = "Blue" };

            TestSqlLoggerFactory.Clear();
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            Assert.Null(await context.Database.SqlQueryRaw<string?>("SELECT SportsExtras AS Value FROM Cars").SingleAsync());

            var details = (await context.Cars.Include(c => c.Details).SingleAsync()).Details;
            Assert.Equal(typeof(CarDetails), details!.GetType());
            Assert.Equal("Blue", details.Color);
        }
    }

    [Fact]
    public virtual async Task Can_replace_TPT_dependent_with_derived_type_and_back()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonComplexTptDependent>(
            seed: context =>
            {
                context.Add(
                    new Car
                    {
                        Id = 1,
                        Name = "Car1",
                        Details = new CarDetails { Id = 1, Color = "Red", Specs = new CarSpecs { Doors = 2 } }
                    });

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync();
            context.Remove(car.Details!);
            car.Details = new SportsCarDetails
            {
                Id = 1,
                Color = "Blue",
                Specs = new CarSpecs { Doors = 3 },
                Extras = new CarSpecs { Doors = 4 }
            };

            TestSqlLoggerFactory.Clear();
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var car = await context.Cars.Include(c => c.Details).SingleAsync();
            var details = Assert.IsType<SportsCarDetails>(car.Details);
            Assert.Equal(3, details.Specs.Doors);
            Assert.Equal(4, details.Extras.Doors);

            context.Remove(details);
            car.Details = new CarDetails { Id = 1, Color = "Green", Specs = new CarSpecs { Doors = 5 } };
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var details = (await context.Cars.Include(c => c.Details).SingleAsync()).Details;
            Assert.Equal(typeof(CarDetails), details!.GetType());
            Assert.Equal(5, details.Specs.Doors);
        }
    }

    protected class ContextJsonOnlyDerivedDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Car> Cars
            => Set<Car>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Car>(b =>
            {
                b.Property(c => c.Id).ValueGeneratedNever();
                b.HasOne(c => c.Details).WithOne().HasForeignKey<CarDetails>(d => d.Id);
            });
            modelBuilder.Entity<CarDetails>(b =>
            {
                b.ToTable("Cars");
                b.Ignore(d => d.Specs);
            });
            modelBuilder.Entity<SportsCarDetails>().ComplexProperty(d => d.Extras, sb => sb.ToJson("SportsExtras"));
        }
    }

    private static Task SeedSportsCar(DbContext context)
    {
        context.Add(
            new Car
            {
                Id = 1,
                Name = "Car1",
                Details = new SportsCarDetails
                {
                    Id = 1,
                    Color = "Red",
                    Specs = new CarSpecs { Doors = 2 },
                    Extras = new CarSpecs { Doors = 20 }
                }
            });

        return context.SaveChangesAsync();
    }

    protected class ContextJsonDistinctSiblingDependents(DbContextOptions options) : ContextJsonSiblingDependents(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<SportsCarDetails>().ComplexProperty(d => d.Extras, sb => sb.ToJson("SportsExtras"));
            modelBuilder.Entity<FamilyCarDetails>().ComplexProperty(d => d.Extras, sb => sb.ToJson("FamilyExtras"));
        }
    }

    protected class ContextJsonSiblingDependents(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Car> Cars
            => Set<Car>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Car>(b =>
            {
                b.Property(c => c.Id).ValueGeneratedNever();
                b.HasOne(c => c.Details).WithOne().HasForeignKey<CarDetails>(d => d.Id);
            });
            modelBuilder.Entity<CarDetails>(b =>
            {
                b.ToTable("Cars");
                b.ComplexProperty(d => d.Specs, sb => sb.ToJson("Specs"));
            });
            modelBuilder.Entity<SportsCarDetails>().ComplexProperty(d => d.Extras, sb => sb.ToJson("Extras"));
            modelBuilder.Entity<FamilyCarDetails>().ComplexProperty(d => d.Extras, sb => sb.ToJson("Extras"));
        }
    }

    protected class FamilyCarDetails : CarDetails
    {
        public CarSpecs Extras { get; set; } = null!;
    }

    [Fact]
    public virtual async Task Can_query_optional_dependent_with_only_json_complex_collection()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonOnlyComplexCollectionDependent>(
            seed: context =>
            {
                context.AddRange(
                    new Boat
                    {
                        Id = 1,
                        Name = "Boat1",
                        Details = new BoatDetails { Id = 1, Specs = [new CarSpecs { Doors = 1 }] }
                    },
                    new Boat
                    {
                        Id = 2,
                        Name = "Boat2",
                        Details = new BoatDetails { Id = 2, Specs = [] }
                    },
                    new Boat { Id = 3, Name = "Boat3" });

                return context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            TestSqlLoggerFactory.Clear();

            var boats = await context.Boats.Include(b => b.Details).OrderBy(b => b.Id).ToListAsync();
            Assert.Equal(1, Assert.Single(boats[0].Details!.Specs).Doors);
            Assert.Empty(boats[1].Details!.Specs);
            Assert.Null(boats[2].Details);

            Assert.Equal([1, 2], await context.Set<BoatDetails>().OrderBy(d => d.Id).Select(d => d.Id).ToListAsync());
            Assert.Equal(3, (await context.Boats.SingleAsync(b => b.Details == null)).Id);
            Assert.Equal([1, 2], await context.Boats.Where(b => b.Details != null).OrderBy(b => b.Id).Select(b => b.Id).ToListAsync());

            context.Remove(boats[0].Details!);
            await context.SaveChangesAsync();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var boats = await context.Boats.Include(b => b.Details).OrderBy(b => b.Id).ToListAsync();

            Assert.Null(boats[0].Details);
            Assert.NotNull(boats[1].Details);
            Assert.Null(boats[2].Details);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual async Task Can_query_optional_dependent_with_nullable_json_and_scalar_properties(bool buffered)
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonNullableDependent>(
            onConfiguring: o => o.ConfigureWarnings(w => w.Log(RelationalEventId.OptionalDependentWithoutIdentifyingPropertyWarning)),
            addServices: buffered ? s => s.AddScoped<IExecutionStrategyFactory, BufferingExecutionStrategyFactory>() : null,
            seed: context =>
            {
                context.AddRange(
                    new Gadget { Id = 1 },
                    new Gadget { Id = 2, Details = new GadgetDetails { Id = 2, Specs = new CarSpecs { Doors = 42 } } },
                    new Gadget { Id = 3, Details = new GadgetDetails { Id = 3, Label = "scalar-only" } });

                return context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var gadgets = context.Gadgets;
        var details = context.Set<GadgetDetails>();

        TestSqlLoggerFactory.Clear();

        var principals = await gadgets.Include(g => g.Details).OrderBy(g => g.Id).ToListAsync();
        Assert.Null(principals[0].Details);
        Assert.Equal(42, principals[1].Details!.Specs!.Doors);
        Assert.Null(principals[1].Details!.Label);
        Assert.Equal("scalar-only", principals[2].Details!.Label);
        Assert.Null(principals[2].Details!.Specs);

        Assert.Equal([2, 3], await details.OrderBy(d => d.Id).Select(d => d.Id).ToListAsync());
        Assert.Equal([1], await gadgets.Where(g => g.Details == null).Select(g => g.Id).ToListAsync());
        Assert.Equal([2, 3], await gadgets.Where(g => g.Details != null).OrderBy(g => g.Id).Select(g => g.Id).ToListAsync());

        var dependents = await details.OrderBy(d => d.Id).ToListAsync();
        Assert.Equal(42, dependents[0].Specs!.Doors);
        Assert.Equal("scalar-only", dependents[1].Label);
        Assert.Null(dependents[1].Specs);

        // Columns in a different order than the model's use the reader's index map
        context.ChangeTracker.Clear();
        var raw = (await context.Set<GadgetDetails>().FromSqlRaw("SELECT Specs, Id, Label FROM Gadgets").AsNoTracking().ToListAsync())
            .Where(d => d != null)
            .OrderBy(d => d.Id)
            .ToList();
        Assert.Equal([2, 3], raw.Select(d => d.Id));
        Assert.Equal(42, raw[0].Specs!.Doors);
        Assert.Equal("scalar-only", raw[1].Label);
        Assert.Null(raw[1].Specs);
    }

    protected class ContextJsonNullableDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Gadget> Gadgets
            => Set<Gadget>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Gadget>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne(e => e.Details).WithOne().HasForeignKey<GadgetDetails>(d => d.Id);
            });
            modelBuilder.Entity<GadgetDetails>(b =>
            {
                b.ToTable("Gadgets");
                b.ComplexProperty(d => d.Specs, sb => sb.ToJson());
            });
        }
    }

    protected class Gadget
    {
        public int Id { get; set; }
        public GadgetDetails? Details { get; set; }
    }

    protected class GadgetDetails
    {
        public int Id { get; set; }
        public string? Label { get; set; }
        public CarSpecs? Specs { get; set; }
    }

    // A retrying strategy makes queries buffer their results; this one never retries
    protected class BufferingExecutionStrategyFactory(ExecutionStrategyDependencies dependencies) : IExecutionStrategyFactory
    {
        public IExecutionStrategy Create()
            => new BufferingExecutionStrategy(dependencies);
    }

    protected class BufferingExecutionStrategy(ExecutionStrategyDependencies dependencies)
        : ExecutionStrategy(dependencies, maxRetryCount: 1, maxRetryDelay: TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception)
            => false;
    }

    protected class ContextJsonOnlyComplexCollectionDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Boat> Boats
            => Set<Boat>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Boat>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne(e => e.Details).WithOne().HasForeignKey<BoatDetails>(d => d.Id);
            });
            modelBuilder.Entity<BoatDetails>(b =>
            {
                b.ToTable("Boats");
                b.ComplexCollection(d => d.Specs, sb => sb.ToJson());
            });
        }
    }

    protected class Boat
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public BoatDetails? Details { get; set; }
    }

    protected class BoatDetails
    {
        public int Id { get; set; }
        public List<CarSpecs> Specs { get; set; } = [];
    }

    protected class ContextJsonOnlyComplexDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Bike> Bikes
            => Set<Bike>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Bike>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne(e => e.Details).WithOne().HasForeignKey<BikeDetails>(d => d.Id);
            });
            modelBuilder.Entity<BikeDetails>(b =>
            {
                b.ToTable("Bikes");
                b.ComplexProperty(d => d.Specs, sb => sb.ToJson());
            });
        }
    }

    protected class Bike
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public BikeDetails? Details { get; set; }
    }

    protected class BikeDetails
    {
        public int Id { get; set; }
        public CarSpecs Specs { get; set; } = null!;
    }

    protected class ContextJsonComplexTptDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Car> Cars
            => Set<Car>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Car>(b =>
            {
                b.Property(c => c.Id).ValueGeneratedNever();
                b.HasOne(c => c.Details).WithOne().HasForeignKey<CarDetails>(d => d.Id);
            });
            modelBuilder.Entity<CarDetails>(b =>
            {
                b.ToTable("Cars");
                b.UseTptMappingStrategy();
                b.ComplexProperty(d => d.Specs, sb => sb.ToJson("Specs"));
            });
            modelBuilder.Entity<SportsCarDetails>(b =>
            {
                b.ToTable("SportsCarDetails");
                b.ComplexProperty(d => d.Extras, sb => sb.ToJson("Specs"));
            });
        }
    }

    protected class ContextJsonComplexDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Car> Cars
            => Set<Car>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Car>(b =>
            {
                b.Property(c => c.Id).ValueGeneratedNever();
                b.HasOne(c => c.Details).WithOne().HasForeignKey<CarDetails>(d => d.Id);
            });
            modelBuilder.Entity<CarDetails>(b =>
            {
                b.ToTable("Cars");
                b.ComplexProperty(d => d.Specs, sb => sb.ToJson());
            });
        }
    }

    protected class Car
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public CarDetails? Details { get; set; }
    }

    protected class CarDetails
    {
        public int Id { get; set; }
        public string Color { get; set; } = null!;
        public CarSpecs Specs { get; set; } = null!;
    }

    protected class SportsCarDetails : CarDetails
    {
        public CarSpecs Extras { get; set; } = null!;
    }

    protected class CarSpecs
    {
        public int Doors { get; set; }
    }

    protected class ContextConcurrencyTokenDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Document> Documents
            => Set<Document>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Document>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne(e => e.Signature).WithOne().HasForeignKey<DocumentSignature>(s => s.Id);
            });
            modelBuilder.Entity<DocumentSignature>(b =>
            {
                b.ToTable("Documents");
                b.Property(s => s.Hash).IsConcurrencyToken();
            });
        }
    }

    protected class ContextSharedConcurrencyTokenDependent(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Document> Documents
            => Set<Document>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Document>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Property<string>("Hash").IsConcurrencyToken();
                b.HasOne(e => e.Signature).WithOne().HasForeignKey<DocumentSignature>(s => s.Id);
            });
            modelBuilder.Entity<DocumentSignature>(b =>
            {
                b.ToTable("Documents");
                b.Property(s => s.Hash).IsConcurrencyToken();
                b.Property(s => s.Data).IsRequired();
            });
        }
    }

    protected class Document
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public DocumentSignature? Signature { get; set; }
    }

    protected class DocumentSignature
    {
        public int Id { get; set; }
        public string Hash { get; set; } = null!;
        public byte[]? Data { get; set; }
    }

    protected class Context29196(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Order> Orders
            => Set<Order>();

        public DbSet<DetailedOrder> DetailedOrders
            => Set<DetailedOrder>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<DetailedOrder>(dob =>
            {
                dob.ToTable("Orders");
                dob.Property(o => o.Status).HasColumnName("Status");
                dob.Property(o => o.Version).IsRowVersion().HasColumnName("Version");
            });

            modelBuilder.Entity<Order>(ob =>
            {
                ob.ToTable("Orders");
                ob.Property(o => o.Status).HasColumnName("Status");
                ob.HasOne(o => o.DetailedOrder).WithOne().HasForeignKey<DetailedOrder>(o => o.Id);
                ob.Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");
            });
        }

        public Task SeedAsync()
        {
            Add(
                new Order
                {
                    Status = OrderStatus.Pending,
                    DetailedOrder = new DetailedOrder
                    {
                        Status = OrderStatus.Pending,
                        ShippingAddress = "221 B Baker St, London",
                        BillingAddress = "11 Wall Street, New York"
                    }
                });

            return SaveChangesAsync();
        }
    }

    public class DetailedOrder
    {
        public int Id { get; set; }
        public OrderStatus? Status { get; set; }
        public string? BillingAddress { get; set; }
        public string? ShippingAddress { get; set; }
        public byte[] Version { get; set; } = null!;
    }

    public class Order
    {
        public int Id { get; set; }
        public OrderStatus? Status { get; set; }
        public DetailedOrder? DetailedOrder { get; set; }
    }

    public enum OrderStatus
    {
        Pending,
        Shipped
    }

    public void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    protected override string NonSharedStoreName
        => "TableSplittingTest";

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    protected ContextFactory<TransportationContext>? ContextFactory { get; private set; }
    protected ContextFactory<SharedTableContext>? SharedContextFactory { get; private set; }

    protected void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);

    protected virtual void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vehicle>(eb =>
        {
            eb.HasDiscriminator<string>("Discriminator");
            eb.Property<string>("Discriminator").HasColumnName("Discriminator");
            eb.ToTable("Vehicles");
        });
        modelBuilder.Entity<CompositeVehicle>();

        modelBuilder.Entity<Engine>().ToTable("Vehicles")
            .Property(e => e.Computed).ValueGeneratedOnAddOrUpdate();
        modelBuilder.Entity<Operator>().ToTable("Vehicles");
        modelBuilder.Entity<OperatorDetails>().ToTable("Vehicles");
        modelBuilder.Entity<FuelTank>().ToTable("Vehicles");
    }

    protected virtual void OnModelCreatingComplex(ModelBuilder modelBuilder)
    {
        OnModelCreating(modelBuilder);
        modelBuilder.Ignore<ContinuousCombustionEngine>();
        modelBuilder.Ignore<SolidRocket>();
        modelBuilder.Ignore<FuelTank>();
        modelBuilder.Ignore<SolidFuelTank>();
        modelBuilder.Ignore<LicensedOperator>();
        modelBuilder.Ignore<OperatorDetails>();
        modelBuilder.Entity<Operator>(ob => ob.ComplexProperty(o => o.Details)
            .IsRequired()
            .Ignore(o => o.VehicleName));
        modelBuilder.Entity<Engine>(vb => vb.ToTable("Vehicles"));
        modelBuilder.Entity<CombustionEngine>(vb =>
        {
            vb.ComplexProperty(
                v => v.FuelTank, eb =>
                {
                    eb.IsRequired();
                    eb.Ignore(f => f.Engine);
                    eb.Ignore(f => f.Vehicle);
                });
            vb.ToTable("Vehicles");
        });
        modelBuilder.Entity<IntermittentCombustionEngine>().ToTable("Vehicles");
        modelBuilder.Entity<PoweredVehicle>().ToTable("Vehicles");
        modelBuilder.Entity<CompositeVehicle>().ToTable("Vehicles");
    }

    protected virtual void OnSharedModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MeterReadingDetail>(dob =>
        {
            dob.ToTable("MeterReadings");
            dob.Property(o => o.ReadingStatus).HasColumnName("ReadingStatus");
        });
        modelBuilder.Entity<MeterReading>(ob =>
        {
            ob.ToTable("MeterReadings");
            ob.Property(o => o.ReadingStatus).HasColumnName("ReadingStatus");
            ob.HasOne(o => o.MeterReadingDetails).WithOne()
                .HasForeignKey<MeterReadingDetail>(o => o.Id);
        });
    }

    protected async Task InitializeAsync(Action<ModelBuilder> onModelCreating, bool seed = true)
        => ContextFactory = await InitializeNonSharedTest<TransportationContext>(
            onModelCreating, shouldLogCategory: _ => true, seed: seed ? c => c.SeedAsync() : null);

    protected async Task InitializeSharedAsync(Action<ModelBuilder> onModelCreating, bool sensitiveLogEnabled = true)
        => SharedContextFactory = await InitializeNonSharedTest<SharedTableContext>(
            onModelCreating,
            shouldLogCategory: _ => true,
            onConfiguring: options => options.ConfigureWarnings(w => w.Log(RelationalEventId.OptionalDependentWithAllNullPropertiesWarning))
                .ConfigureWarnings(w => w.Log(RelationalEventId.OptionalDependentWithoutIdentifyingPropertyWarning))
                .EnableSensitiveDataLogging(sensitiveLogEnabled));

    protected virtual TransportationContext CreateContext()
        => ContextFactory!.CreateDbContext();

    protected virtual SharedTableContext CreateSharedContext()
        => SharedContextFactory!.CreateDbContext();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        ContextFactory = null;
        SharedContextFactory = null;
    }

    protected class AnimalContext(DbContextOptions options) : PoolableDbContext(options)
    {
        public DbSet<Animal> Animals { get; set; } = null!;
    }

    protected abstract class Animal
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }

    protected class Dog : Animal;

    protected class Cat : Animal
    {
        public CatProfile? Profile { get; set; }
    }

    protected class CatProfile
    {
        public int Id { get; set; }
        public string? Note { get; set; }
    }

    protected class Lion : Animal
    {
        public LionProfile? Profile { get; set; }
    }

    protected class LionProfile
    {
        public int Id { get; set; }
        public string? Note { get; set; }
        public LionProfileDetails? Details { get; set; }
    }

    protected class LionProfileDetails
    {
        public int Id { get; set; }
        public string? Text { get; set; }
    }

    protected class PetContext(DbContextOptions options) : PoolableDbContext(options)
    {
        public DbSet<Pet> Pets { get; set; } = null!;
    }

    protected abstract class Pet
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public PetProfile? Profile { get; set; }
    }

    protected class Puppy : Pet;

    protected class Kitten : Pet;

    protected class PetProfile
    {
        public int Id { get; set; }
        public string Note { get; set; } = null!;
    }

    protected class SharedTableContext(DbContextOptions options) : PoolableDbContext(options)
    {
        public DbSet<MeterReading> MeterReadings { get; set; } = null!;
        public DbSet<MeterReadingDetail> MeterReadingDetails { get; set; } = null!;
    }

    protected class MeterReading
    {
        public int Id { get; set; }
        public MeterReadingStatus? ReadingStatus { get; set; }
        public MeterReadingDetail? MeterReadingDetails { get; set; }
    }

    protected class MeterReadingDetail
    {
        public int Id { get; set; }
        public MeterReadingStatus? ReadingStatus { get; set; }
        public string? CurrentRead { get; set; }
        public string? PreviousRead { get; set; }
    }

    protected enum MeterReadingStatus
    {
        Running = 0,
        NotAccessible = 2
    }
}
