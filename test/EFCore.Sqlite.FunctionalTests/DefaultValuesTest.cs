// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

namespace Microsoft.EntityFrameworkCore;

public class DefaultValuesTest : SharedStoreFixtureBase<DbContext>
{
    [Fact]
    public void Can_use_SQLite_default_values()
    {
        using (var context = CreateChipsContext())
        {
            var honeyDijon = context.Add(
                new KettleChips { Name = "Honey Dijon" }).Entity;
            var buffaloBleu = context.Add(
                new KettleChips { Name = "Buffalo Bleu", BestBuyDate = new DateTime(2111, 1, 11) }).Entity;

            context.SaveChanges();

            Assert.Equal(new DateTime(2035, 9, 25), honeyDijon.BestBuyDate);
            Assert.Equal(new DateTime(2111, 1, 11), buffaloBleu.BestBuyDate);
        }

        using (var context = CreateChipsContext())
        {
            Assert.Equal(new DateTime(2035, 9, 25), context.Chips.Single(c => c.Name == "Honey Dijon").BestBuyDate);
            Assert.Equal(new DateTime(2111, 1, 11), context.Chips.Single(c => c.Name == "Buffalo Bleu").BestBuyDate);
        }
    }

    [Fact]
    public void Can_use_infinity_as_default_value_and_constant()
    {
        using (var context = CreateChipsContext())
        {
            var chips = context.Add(new KettleChips { Name = "Sea Salt" }).Entity;

            context.SaveChanges();

            Assert.Equal(double.PositiveInfinity, chips.MaxWeight);
            Assert.Equal(float.PositiveInfinity, chips.MaxPrice);
        }

        using (var context = CreateChipsContext())
        {
            var chips = context.Chips.Single(
                c => c.Name == "Sea Salt"
                    && c.MaxWeight == double.PositiveInfinity
                    && c.MaxPrice > float.NegativeInfinity);

            Assert.Equal(double.PositiveInfinity, chips.MaxWeight);
            Assert.Equal(float.PositiveInfinity, chips.MaxPrice);
        }
    }

    protected override string StoreName
        => "DefaultKettleChips";

    protected override ITestStoreFactory TestStoreFactory
        => SqliteTestStoreFactory.Instance;

    protected override Type ContextType { get; } = typeof(ChipsContext);

    private ChipsContext CreateChipsContext()
        => (ChipsContext)CreateContext();

    private class ChipsContext(DbContextOptions options) : PoolableDbContext(options)
    {
        // ReSharper disable once UnusedAutoPropertyAccessor.Local
        public DbSet<KettleChips> Chips { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<KettleChips>(
                b =>
                {
                    b.Property(e => e.BestBuyDate).HasDefaultValue(new DateTime(2035, 9, 25));
                    b.Property(e => e.MaxWeight).HasDefaultValue(double.PositiveInfinity);
                    b.Property(e => e.MaxPrice).HasDefaultValue(float.PositiveInfinity);
                });
    }

    private class KettleChips
    {
        // ReSharper disable once UnusedMember.Local
        public int Id { get; set; }

        public string Name { get; set; } = null!;
        public DateTime BestBuyDate { get; set; }
        public double MaxWeight { get; set; }
        public float MaxPrice { get; set; }
    }
}
