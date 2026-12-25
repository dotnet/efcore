// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore;

public class EntitySplittingSqlServerTest(NonSharedFixture fixture, ITestOutputHelper testOutputHelper)
    : EntitySplittingTestBase(fixture, testOutputHelper)
{
    [Fact]
    public virtual async Task Can_roundtrip_with_triggers()
    {
        await InitializeAsync(
            modelBuilder =>
            {
                OnModelCreating(modelBuilder);

                modelBuilder.Entity<MeterReading>(ob => ob.SplitToTable(
                    "MeterReadingDetails", t => t.HasTrigger("MeterReadingsDetails_Trigger")));
            },
            sensitiveLogEnabled: false,
            seed: c => c.Database.ExecuteSqlRawAsync(
                @"
CREATE OR ALTER TRIGGER [MeterReadingsDetails_Trigger]
ON [MeterReadingDetails]
FOR INSERT, UPDATE, DELETE AS
BEGIN
	IF @@ROWCOUNT = 0
		return
END"));

        await using (var context = CreateContext())
        {
            var meterReading = new MeterReading { ReadingStatus = MeterReadingStatus.NotAccesible, CurrentRead = "100" };

            await context.AddAsync(meterReading);

            TestSqlLoggerFactory.Clear();

            await context.SaveChangesAsync();

            Assert.DoesNotContain(TestSqlLoggerFactory.Log, l => l.Level == LogLevel.Warning);
        }

        await using (var context = CreateContext())
        {
            var reading = await context.MeterReadings.SingleAsync();

            Assert.Equal(MeterReadingStatus.NotAccesible, reading.ReadingStatus);
            Assert.Equal("100", reading.CurrentRead);
        }
    }

    [Fact(Skip = "Issue #27971")]
    public virtual async Task Creates_foreign_key_renamed_on_main_table_and_fragment_with_unique_names()
    {
        // SQL Server requires constraint names to be unique in a schema. The foreign key on CustomerId is renamed because of the
        // configured name on the fragment, and it keeps different names on the main table and the fragment
        await InitializeAsync(modelBuilder => modelBuilder.Entity<Order>(b =>
        {
            b.ToTable("Orders", t => t.Property(o => o.CustomerId).HasColumnName("CustomerId"));
            b.SplitToTable("OrderDetails", t =>
            {
                t.Property(o => o.CustomerId).HasColumnName("CustomerId");
                t.Property(o => o.OtherCustomerId);
                t.Property(o => o.Notes);
            });
            b.HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Customer>().WithMany().HasForeignKey(o => o.OtherCustomerId).OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_OrderDetails_Customer_CustomerId");
        }));

        await using var context = CreateContext();
        var names = await context.Database
            .SqlQueryRaw<string>("SELECT [name] AS [Value] FROM [sys].[foreign_keys] WHERE [parent_object_id] IN (OBJECT_ID('Orders'), OBJECT_ID('OrderDetails'))")
            .ToListAsync();

        Assert.Equal(4, names.Count);
        Assert.Contains("FK_OrderDetails_Customer_CustomerId", names);
    }

    public override async Task Can_roundtrip()
    {
        await base.Can_roundtrip();

        AssertSql(
            """
@p0='2' (Nullable = true)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [MeterReadings] ([ReadingStatus])
OUTPUT INSERTED.[Id]
VALUES (@p0);
""",
            //
            """
@p1='1'
@p2='100' (Size = 4000)
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [MeterReadingDetails] ([Id], [CurrentRead], [PreviousRead])
VALUES (@p1, @p2, @p3);
""",
            //
            """
SELECT TOP(2) [m].[Id], [m0].[CurrentRead], [m0].[PreviousRead], [m].[ReadingStatus]
FROM [MeterReadings] AS [m]
INNER JOIN [MeterReadingDetails] AS [m0] ON [m].[Id] = [m0].[Id]
""");
    }

    protected class Customer
    {
        public int Id { get; set; }
    }

    protected class Order
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public int OtherCustomerId { get; set; }
        public string? Notes { get; set; }
    }

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;
}
