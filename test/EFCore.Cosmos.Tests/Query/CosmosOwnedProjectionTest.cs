// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Cosmos.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class CosmosOwnedProjectionTest
{
    [Fact]
    public void Owned_projection_without_owner_key_throws_configurable_warning_by_default()
    {
        using var context = CreateContext(ignoreWarning: false);

        var exception = Assert.Throws<InvalidOperationException>(
            () => context.Set<Owner>().Select(e => e.Reference).ToQueryString());

        Assert.Equal(
            CoreStrings.WarningAsErrorTemplate(
                CoreEventId.OwnedEntitiesWithoutOwnerWarning,
                CoreStrings.OwnedEntitiesCannotBeTrackedWithoutTheirOwner,
                "CoreEventId.OwnedEntitiesWithoutOwnerWarning"),
            exception.Message);
    }

    [Fact]
    public void Owned_projection_with_warning_ignored_still_needs_owner_key_for_tracking()
    {
        using var context = CreateContext(ignoreWarning: true);

        var exception = Assert.Throws<InvalidOperationException>(
            () => context.Set<Owner>().Select(e => e.Reference).ToQueryString());

        Assert.Equal(
            CosmosStrings.TrackingOwnedEntityProjectionMissingOwnerKey(nameof(Owner.Id), nameof(Owner)),
            exception.Message);

        Assert.Contains(
            """c["Reference"]""",
            context.Set<Owner>().Select(e => new { e.Reference, e.Id }).ToQueryString());
    }

    private static ProjectionContext CreateContext(bool ignoreWarning)
    {
        var options = new DbContextOptionsBuilder()
            .UseCosmos(CosmosTestEnvironment.DefaultConnection, CosmosTestEnvironment.AuthToken, nameof(CosmosOwnedProjectionTest));

        if (ignoreWarning)
        {
            options.ConfigureWarnings(w => w.Ignore(CoreEventId.OwnedEntitiesWithoutOwnerWarning));
        }

        return new ProjectionContext(options.Options);
    }

    private class ProjectionContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Owner>(b =>
            {
                b.HasPartitionKey(e => e.Id);
                b.OwnsOne(e => e.Reference);
            });
    }

    private class Owner
    {
        public string Id { get; set; } = null!;
        public Owned Reference { get; set; } = null!;
    }

    private class Owned
    {
        public string Name { get; set; } = null!;
    }
}
