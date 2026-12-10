// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable MemberCanBePrivate.Local
// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedAutoPropertyAccessor.Local
// ReSharper disable InconsistentNaming

using System.Collections;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;

namespace Microsoft.EntityFrameworkCore.ChangeTracking.Internal;

public class StateManagerTest
{
    [Theory]
    [InlineData(30000, false, CascadeTiming.Immediate)]
    [InlineData(1000, true, CascadeTiming.Immediate)]
    [InlineData(1000, true, CascadeTiming.OnSaveChanges)]
    public void Cascade_delete_continues_through_a_long_tracked_chain(int count, bool autoDetectChanges, CascadeTiming timing)
    {
        var options = new DbContextOptionsBuilder<CascadeWithoutNavigationContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using (var context = new CascadeWithoutNavigationContext(options))
        {
            context.AddRange(
                Enumerable.Range(1, count).Select(i => new CascadeNode { Id = i, ParentId = i == 1 ? null : i - 1 }));
            context.SaveChanges();
        }

        using var queryContext = new CascadeWithoutNavigationContext(options);
        var nodes = queryContext.Set<CascadeNode>().OrderBy(e => e.Id).ToList();
        _ = queryContext.Entry(nodes[^1]);
        var entries = queryContext.ChangeTracker.Entries<CascadeNode>().OrderBy(e => e.Entity.Id).ToList();
        queryContext.ChangeTracker.AutoDetectChangesEnabled = autoDetectChanges;
        queryContext.ChangeTracker.CascadeDeleteTiming = timing;
        queryContext.Remove(nodes[0]);

        Assert.Equal(count, nodes.Count);
        Assert.All(
            entries.Skip(1),
            entry => Assert.Equal(
                timing == CascadeTiming.Immediate ? EntityState.Deleted : EntityState.Unchanged,
                entry.State));

        Assert.Equal(count, queryContext.SaveChanges());
        Assert.Empty(queryContext.ChangeTracker.Entries());
        Assert.Empty(queryContext.Set<CascadeNode>());
    }

    [Fact]
    public void Detecting_changes_on_a_deep_dependent_processes_principals_first()
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, 30000);
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var entry = context.Entry(nodes[^1]);
        var detected = new List<int>();
        context.ChangeTracker.DetectingEntityChanges += (_, args) => detected.Add(((CascadeNode)args.Entry.Entity).Id);

        entry.DetectChanges();

        Assert.Equal(Enumerable.Range(1, nodes.Count), detected);
    }

    [Fact]
    public void Detecting_changes_processes_principals_first()
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, 80);
        var entry = context.Entry(nodes[^1]);
        var detected = new List<int>();
        context.ChangeTracker.DetectingEntityChanges += (_, args) => detected.Add(((CascadeNode)args.Entry.Entity).Id);

        entry.DetectChanges();

        Assert.Equal(Enumerable.Range(1, 80), detected);
    }

    [Fact]
    public void Detecting_changes_can_be_retried_after_a_deep_callback_throws()
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, 80);
        var entry = context.Entry(nodes[^1]);

        void ThrowOnDetectingChanges(object? sender, DetectEntityChangesEventArgs args)
        {
            if (((CascadeNode)args.Entry.Entity).Id == 25)
            {
                throw new InvalidOperationException("Detection interrupted");
            }
        }

        context.ChangeTracker.DetectingEntityChanges += ThrowOnDetectingChanges;
        Assert.Equal("Detection interrupted", Assert.Throws<InvalidOperationException>(() => entry.DetectChanges()).Message);
        context.ChangeTracker.DetectingEntityChanges -= ThrowOnDetectingChanges;

        var detected = new List<int>();
        context.ChangeTracker.DetectingEntityChanges += (_, args) => detected.Add(((CascadeNode)args.Entry.Entity).Id);
        entry.DetectChanges();
        Assert.Equal(Enumerable.Range(1, 80), detected);
    }

    [Theory]
    [InlineData(10, false, false)]
    [InlineData(80, false, false)]
    [InlineData(80, true, false)]
    [InlineData(10, true, true)]
    [InlineData(80, true, true)]
    public void Cascade_delete_preserves_depth_first_order_and_reentrant_cascades(int depth, bool force, bool immediateDuringForce)
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, depth);
        var sibling = new CascadeNode { Id = 200, ParentId = 1 };
        var siblingChild = new CascadeNode { Id = 201, ParentId = 200 };
        var other = TrackCascadeChain(context, 1000, 2);
        context.Attach(sibling);
        context.Attach(siblingChild);

        if (force)
        {
            context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;
        }

        var changed = new List<int>();
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (args.NewState != EntityState.Deleted)
            {
                return;
            }

            var id = ((CascadeNode)args.Entry.Entity).Id;
            changed.Add(id);
            if (id == depth / 2)
            {
                context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Immediate;
                context.Remove(other[0]);
                Assert.All(other, node => Assert.Equal(EntityState.Deleted, context.Entry(node).State));
                if (force && !immediateDuringForce)
                {
                    context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;
                }
            }
        };

        context.Remove(nodes[0]);
        if (force)
        {
            if (immediateDuringForce)
            {
                context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Immediate;
            }

            context.ChangeTracker.CascadeChanges();
        }

        Assert.Equal(
            Enumerable.Range(1, depth / 2)
                .Concat([1000, 1001])
                .Concat(Enumerable.Range(depth / 2 + 1, depth - depth / 2))
                .Concat([200, 201]),
            changed);
        Assert.All(nodes, node => Assert.Equal(EntityState.Deleted, context.Entry(node).State));
        Assert.Equal(EntityState.Deleted, context.Entry(sibling).State);
        Assert.Equal(EntityState.Deleted, context.Entry(siblingChild).State);
    }

    [Fact]
    public void Cascade_delete_depth_is_restored_after_a_callback_throws()
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var interrupted = TrackCascadeChain(context, 1, 80);
        var other = TrackCascadeChain(context, 1000, 80);

        void ThrowOnStateChanged(object? sender, EntityStateChangedEventArgs args)
        {
            if (args.NewState == EntityState.Deleted && ((CascadeNode)args.Entry.Entity).Id == 50)
            {
                throw new InvalidOperationException("Cascade interrupted");
            }
        }

        context.ChangeTracker.StateChanged += ThrowOnStateChanged;
        Assert.Equal("Cascade interrupted", Assert.Throws<InvalidOperationException>(() => context.Remove(interrupted[0])).Message);
        context.ChangeTracker.StateChanged -= ThrowOnStateChanged;

        context.Remove(other[0]);
        Assert.All(other, node => Assert.Equal(EntityState.Deleted, context.Entry(node).State));
        Assert.Equal(EntityState.Unchanged, context.Entry(interrupted[50]).State);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Cascade_delete_enumerates_and_disposes_supplied_foreign_keys_once(bool dependents, bool throwFromCallback)
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, dependents ? 3 : 1);
        context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;
        var entry = context.Remove(nodes[0]).GetInfrastructure();
        var foreignKeys = entry.EntityType.GetReferencingForeignKeys().ToList();
        var enumerations = 0;
        var disposals = 0;

        IEnumerable<IForeignKey> ForeignKeys()
        {
            Assert.Equal(1, ++enumerations);
            try
            {
                yield return foreignKeys.Single(fk => fk.DeclaringEntityType.ClrType == typeof(CascadeLeaf));
                yield return foreignKeys.Single(fk => fk.DeclaringEntityType.ClrType == typeof(CascadeNode));
            }
            finally
            {
                disposals++;
            }
        }

        if (throwFromCallback)
        {
            context.ChangeTracker.StateChanged += (_, args) =>
            {
                if (ReferenceEquals(args.Entry.Entity, nodes[1])
                    && args.NewState == EntityState.Deleted)
                {
                    throw new InvalidOperationException("Cascade interrupted");
                }
            };

            Assert.Equal(
                "Cascade interrupted",
                Assert.Throws<InvalidOperationException>(
                    () => GetStateManager(context).CascadeDelete(entry, force: true, foreignKeys: ForeignKeys())).Message);
            Assert.Equal(EntityState.Deleted, context.Entry(nodes[1]).State);
            Assert.Equal(EntityState.Unchanged, context.Entry(nodes[2]).State);
        }
        else
        {
            GetStateManager(context).CascadeDelete(entry, force: true, foreignKeys: ForeignKeys());
            Assert.All(nodes, node => Assert.Equal(EntityState.Deleted, context.Entry(node).State));
        }

        Assert.Equal(1, enumerations);
        Assert.Equal(1, disposals);
    }

    [Fact]
    public void Cascade_delete_detaches_added_dependents_and_their_dependents()
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, 80);
        var added = new CascadeNode { Id = 81, ParentId = 80 };
        var dependent = new CascadeNode { Id = 82, ParentId = 81 };
        context.Add(added);
        context.Attach(dependent);

        context.Remove(nodes[0]);

        Assert.All(nodes, node => Assert.Equal(EntityState.Deleted, context.Entry(node).State));
        Assert.Equal(EntityState.Detached, context.Entry(added).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Cascade_delete_snapshots_dependents_once_before_callbacks_and_preserves_depth_first_order(int count)
    {
        var options = new DbContextOptionsBuilder<CascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ReplaceService<IStateManager, SnapshotStateManager>()
            .Options;
        using var context = new CascadeContext(options);
        var principal = new CascadeNode { Id = 1 };
        var children = Enumerable.Range(2, count).Select(id => new CascadeNode { Id = id, ParentId = 1 }).ToList();
        var grandchildren = children.Select(child => new CascadeNode { Id = 100 + child.Id, ParentId = child.Id }).ToList();
        var late = new CascadeNode { Id = 1000 };
        context.Attach(principal);
        context.AttachRange(children);
        context.AttachRange(grandchildren);
        context.Attach(late);
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;
        var principalEntry = context.Remove(principal).GetInfrastructure();
        var source = children.Select(child => (IUpdateEntry)context.Entry(child).GetInfrastructure()).ToList();
        var lateEntry = context.Entry(late).GetInfrastructure();
        var enumerations = 0;
        var disposals = 0;

        IEnumerable<IUpdateEntry> Dependents()
        {
            Assert.Equal(1, ++enumerations);
            try
            {
                foreach (var entry in source)
                {
                    yield return entry;
                }
            }
            finally
            {
                disposals++;
            }
        }

        var stateManager = (SnapshotStateManager)GetStateManager(context);
        stateManager.Principal = principalEntry;
        var foreignKey = principalEntry.EntityType.GetReferencingForeignKeys()
            .Single(fk => fk.DeclaringEntityType.ClrType == typeof(CascadeNode));
        stateManager.ForeignKey = foreignKey;
        stateManager.Dependents = Dependents();
        var changed = new List<int>();
        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (args.NewState == EntityState.Deleted)
            {
                Assert.Equal(1, enumerations);
                Assert.Equal(1, disposals);
                changed.Add(((CascadeNode)args.Entry.Entity).Id);
                if (count > 0 && ReferenceEquals(args.Entry.Entity, children[0]))
                {
                    callbacks++;
                    Assert.All(grandchildren, grandchild => Assert.Equal(EntityState.Unchanged, context.Entry(grandchild).State));
                    source.Clear();
                    source.Add(lateEntry);
                    principal.Children.Clear();
                    late.ParentId = 1;
                    principal.Children.Add(late);
                }
            }
        };

        stateManager.CascadeDelete(principalEntry, force: true, foreignKeys: [foreignKey]);

        Assert.Equal(1, enumerations);
        Assert.Equal(1, disposals);
        Assert.Equal(count == 0 ? 0 : 1, callbacks);
        Assert.Equal(children.SelectMany(child => new[] { child.Id, 100 + child.Id }), changed);
        Assert.All(children, child => Assert.Equal(EntityState.Deleted, context.Entry(child).State));
        Assert.All(grandchildren, grandchild => Assert.Equal(EntityState.Deleted, context.Entry(grandchild).State));
        Assert.Equal(EntityState.Unchanged, lateEntry.EntityState);
        Assert.Equal(count == 0 ? null : (int?)1, late.ParentId);
        if (count == 0)
        {
            Assert.Empty(principal.Children);
        }
        else
        {
            Assert.Same(late, Assert.Single(principal.Children));
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Cascade_delete_disposes_dependent_and_foreign_key_enumerators_when_snapshot_creation_throws(bool throwFromCurrent)
    {
        var options = new DbContextOptionsBuilder<CascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ReplaceService<IStateManager, SnapshotStateManager>()
            .Options;
        using var context = new CascadeContext(options);
        var principal = new CascadeNode { Id = 1 };
        var first = new CascadeNode { Id = 2, ParentId = 1 };
        var second = new CascadeNode { Id = 3, ParentId = 1 };
        context.AttachRange(principal, first, second);
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;
        var principalEntry = context.Remove(principal).GetInfrastructure();
        var dependents = new ThrowingDependentEnumerable(
            [context.Entry(first).GetInfrastructure(), context.Entry(second).GetInfrastructure()], throwFromCurrent);
        var stateManager = (SnapshotStateManager)GetStateManager(context);
        stateManager.Principal = principalEntry;
        var foreignKey = principalEntry.EntityType.GetReferencingForeignKeys()
            .Single(fk => fk.DeclaringEntityType.ClrType == typeof(CascadeNode));
        stateManager.ForeignKey = foreignKey;
        stateManager.Dependents = dependents;
        var foreignKeyEnumerations = 0;
        var foreignKeyDisposals = 0;

        IEnumerable<IForeignKey> ForeignKeys()
        {
            Assert.Equal(1, ++foreignKeyEnumerations);
            try
            {
                yield return foreignKey;
            }
            finally
            {
                foreignKeyDisposals++;
            }
        }

        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, _) => callbacks++;

        Assert.Equal(
            throwFromCurrent ? "Dependent snapshot Current failed." : "Dependent snapshot MoveNext failed.",
            Assert.Throws<InvalidOperationException>(
                () => stateManager.CascadeDelete(principalEntry, force: true, foreignKeys: ForeignKeys())).Message);

        Assert.Equal(1, dependents.Enumerations);
        Assert.Equal(1, dependents.Disposals);
        Assert.Equal(1, foreignKeyEnumerations);
        Assert.Equal(1, foreignKeyDisposals);
        Assert.Equal(0, callbacks);
        Assert.Equal(EntityState.Deleted, principalEntry.EntityState);
        Assert.Equal(EntityState.Unchanged, context.Entry(first).State);
        Assert.Equal(EntityState.Unchanged, context.Entry(second).State);
    }

    [Fact]
    public void Cascade_delete_nulls_optional_dependents()
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, 80);
        var leaf = new CascadeLeaf { Id = 1, NodeId = 80 };
        context.Attach(leaf);

        context.Remove(nodes[0]);

        Assert.All(nodes, node => Assert.Equal(EntityState.Deleted, context.Entry(node).State));
        Assert.Null(leaf.NodeId);
        Assert.Equal(EntityState.Modified, context.Entry(leaf).State);
    }

    [Fact]
    public void Cascade_delete_detects_a_required_grandchild_removed_from_a_child_collection_by_a_callback()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;
        using var context = new RequiredCascadeContext(options);
        var root = new RequiredCascadeNode { Id = 1 };
        var child = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        var grandchild = new RequiredCascadeNode { Id = 3, ParentId = 2 };
        context.AttachRange(root, child, grandchild);
        var rootEntry = context.Entry(root).GetInfrastructure();
        var childEntry = context.Entry(child).GetInfrastructure();
        var grandchildEntry = context.Entry(grandchild).GetInfrastructure();
        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, root) && args.NewState == EntityState.Deleted)
            {
                callbacks++;
                Assert.Equal(EntityState.Unchanged, childEntry.EntityState);
                Assert.Equal(EntityState.Unchanged, grandchildEntry.EntityState);
                child.Children.Clear();
            }
        };

        context.Remove(root);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Deleted, rootEntry.EntityState);
        Assert.Equal(EntityState.Deleted, childEntry.EntityState);
        Assert.Equal(EntityState.Deleted, grandchildEntry.EntityState);
        Assert.Same(root, child.Parent);
        Assert.Equal(1, child.ParentId);
        Assert.Empty(child.Children);
        Assert.Null(grandchild.Parent);
        Assert.Equal(2, grandchild.ParentId);
    }

    [Fact]
    public void Cascade_delete_handles_a_cycle()
    {
        using var context = new CascadeContext(CreateCascadeOptions());
        var nodes = TrackCascadeChain(context, 1, 80);
        nodes[0].ParentId = 80;
        context.ChangeTracker.DetectChanges();

        context.Remove(nodes[0]);

        Assert.All(nodes, node => Assert.Equal(EntityState.Deleted, context.Entry(node).State));
    }

    [Theory]
    [InlineData(33, CascadeTiming.Immediate)]
    [InlineData(30000, CascadeTiming.Immediate)]
    [InlineData(30000, CascadeTiming.OnSaveChanges)]
    public void Delete_fixup_handles_deep_added_required_bidirectional_chains(int count, CascadeTiming timing)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var nodes = Enumerable.Range(1, count)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id - 1 })
            .ToList();
        context.AddRange(nodes);

        for (var i = 1; i < nodes.Count; i++)
        {
            nodes[i].Parent = nodes[i - 1];
        }

        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.CascadeDeleteTiming = timing;

        context.Remove(nodes[0]);

        Assert.Empty(context.ChangeTracker.Entries());
        foreach (var node in nodes)
        {
            Assert.Null(node.Parent);
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(80)]
    public void Delete_fixup_handles_an_added_required_cycle(int count)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var nodes = Enumerable.Range(1, count)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id == 1 ? count : id - 1 })
            .ToList();
        context.AddRange(nodes);
        for (var i = 0; i < nodes.Count; i++)
        {
            nodes[i].Parent = nodes[(i + count - 1) % count];
        }

        context.ChangeTracker.DetectChanges();

        context.Remove(nodes[0]);

        Assert.All(nodes, node => Assert.Equal(EntityState.Detached, context.Entry(node).State));
        Assert.All(nodes.Skip(1), node => Assert.Null(node.Parent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_fixup_state_is_reset_when_a_failed_context_returns_to_the_pool(bool async)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        var factory = new PooledDbContextFactory<RequiredCascadeContext>(options, poolSize: 1);
        var context = factory.CreateDbContext();
        try
        {
            var principal = new RequiredCascadeNode { Id = 1 };
            var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
            context.AddRange(principal, dependent);
            context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
            context.ChangeTracker.StateChanged += (_, args) =>
            {
                if (args.NewState == EntityState.Detached)
                {
                    throw new InvalidOperationException("Delete fixup interrupted");
                }
            };

            Assert.Equal(
                "Delete fixup interrupted",
                Assert.Throws<InvalidOperationException>(() => context.Remove(principal)).Message);
        }
        finally
        {
            if (async)
            {
                await context.DisposeAsync();
            }
            else
            {
                context.Dispose();
            }
        }

        using var reusedContext = factory.CreateDbContext();
        Assert.Same(context, reusedContext);
        reusedContext.ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        var otherDependent = new RequiredCascadeNode { Id = 1001, ParentId = 1000 };
        reusedContext.AddRange(otherPrincipal, otherDependent);

        reusedContext.Remove(otherPrincipal);

        Assert.Empty(reusedContext.ChangeTracker.Entries());
        Assert.Equal(EntityState.Detached, reusedContext.Entry(otherDependent).State);
        Assert.Null(otherDependent.Parent);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Delete_fixup_disposes_suspended_enumerators_when_a_failed_context_returns_to_the_pool(bool async)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;
        var factory = new PooledDbContextFactory<RequiredCascadeContext>(options, poolSize: 1);
        var context = factory.CreateDbContext();
        List<DisposeTrackingFixupEnumerator> enumerators = [];
        try
        {
            var principal = new RequiredCascadeNode { Id = 1 };
            var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
            var grandchild = new RequiredCascadeNode { Id = 3, Parent = dependent };
            var navigationless = new CascadeChild { Id = 11, ParentId = 2 };
            context.AddRange(principal, dependent, grandchild, navigationless);
            context.ChangeTracker.StateChanged += (_, args) =>
            {
                if (ReferenceEquals(args.Entry.Entity, grandchild)
                    && args.NewState == EntityState.Detached)
                {
                    throw new InvalidOperationException("Suspended fixup interrupted.");
                }
            };

            Assert.Equal(
                "Suspended fixup interrupted.",
                Assert.Throws<InvalidOperationException>(() => context.Remove(principal)).Message);
            enumerators = TrackSuspendedDeleteFixupEnumerators((NavigationFixer)context.GetService<INavigationFixer>());
            Assert.Equal(2, enumerators.Count);
            Assert.All(enumerators, enumerator => Assert.Equal(0, enumerator.Disposals));
        }
        finally
        {
            if (async)
            {
                await context.DisposeAsync();
            }
            else
            {
                context.Dispose();
            }
        }

        Assert.All(enumerators, enumerator => Assert.Equal(1, enumerator.Disposals));
        using var reusedContext = factory.CreateDbContext();
        Assert.Same(context, reusedContext);
        Assert.Empty(reusedContext.ChangeTracker.Entries());
        Assert.Equal(CascadeTiming.Immediate, reusedContext.ChangeTracker.CascadeDeleteTiming);
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        var otherDependent = new RequiredCascadeNode { Id = 1001, Parent = otherPrincipal };
        var otherNavigationless = new CascadeChild { Id = 12, ParentId = 1001 };
        reusedContext.AddRange(otherPrincipal, otherDependent, otherNavigationless);

        reusedContext.Remove(otherPrincipal);

        Assert.Equal(EntityState.Detached, reusedContext.Entry(otherPrincipal).State);
        Assert.Equal(EntityState.Detached, reusedContext.Entry(otherDependent).State);
        Assert.Equal(EntityState.Detached, reusedContext.Entry(otherNavigationless).State);
        Assert.Null(otherDependent.Parent);
        Assert.Empty(reusedContext.ChangeTracker.Entries());
        Assert.Equal(0, reusedContext.SaveChanges());
    }

    [Fact]
    public void Delete_fixup_preserves_reparenting_of_a_queued_detached_entry()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var nodes = Enumerable.Range(1, 80)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id - 1 })
            .ToList();
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(nodes);
        context.Add(otherPrincipal);
        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, nodes[49])
                && args.NewState == EntityState.Detached)
            {
                nodes[49].Parent = otherPrincipal;
            }
        };

        context.Remove(nodes[0]);

        Assert.Equal(EntityState.Detached, context.Entry(nodes[49]).State);
        Assert.Same(otherPrincipal, nodes[49].Parent);
        Assert.Equal(EntityState.Added, context.Entry(otherPrincipal).State);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(80, 32)]
    public void Queued_delete_fixup_preserves_reparenting_of_a_tracked_dependent(int count, int callbackIndex)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var nodes = Enumerable.Range(1, count)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id - 1 })
            .ToList();
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(nodes);
        context.Add(otherPrincipal);
        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, nodes[callbackIndex])
                && args.NewState == EntityState.Detached)
            {
                nodes[callbackIndex + 1].Parent = otherPrincipal;
            }
        };

        context.Remove(nodes[0]);

        Assert.All(nodes.Take(callbackIndex + 1), node => Assert.Equal(EntityState.Detached, context.Entry(node).State));
        Assert.All(nodes.Skip(callbackIndex + 1), node => Assert.Equal(EntityState.Added, context.Entry(node).State));
        Assert.Same(otherPrincipal, nodes[callbackIndex + 1].Parent);
        Assert.Equal(otherPrincipal.Id, nodes[callbackIndex + 1].ParentId);
        Assert.Equal(count - callbackIndex, context.SaveChanges());
    }

    [Theory]
    [InlineData(CascadeTiming.Immediate, false)]
    [InlineData(CascadeTiming.Immediate, true)]
    [InlineData(CascadeTiming.OnSaveChanges, false)]
    [InlineData(CascadeTiming.OnSaveChanges, true)]
    public void Queued_delete_fixup_preserves_reparenting_from_a_LocalView_callback(CascadeTiming timing, bool navigationOnly)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        var child = new RequiredCascadeNode { Id = 3, ParentId = 2 };
        var replacement = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(principal, dependent, child, replacement);
        var local = context.Set<RequiredCascadeNode>().Local;
        var callbacks = 0;
        local.CollectionChanged += (_, args) =>
        {
            if (args.Action == NotifyCollectionChangedAction.Remove
                && ReferenceEquals(Assert.Single(args.OldItems!.Cast<object>()), dependent))
            {
                callbacks++;
                if (navigationOnly)
                {
                    child.Parent = replacement;
                }
                else
                {
                    child.ParentId = replacement.Id;
                }
            }
        };
        context.ChangeTracker.CascadeDeleteTiming = timing;

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Added, context.Entry(child).State);
        Assert.Same(replacement, child.Parent);
        Assert.Equal(1000, child.ParentId);
        Assert.Same(child, Assert.Single(replacement.Children));
        Assert.Equal(2, local.Count);
        Assert.Contains(child, local);
        Assert.Contains(replacement, local);
        Assert.Equal(2, context.SaveChanges());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Queued_delete_fixup_preserves_reparenting_from_detection_callbacks(bool detecting)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        var firstChild = new RequiredCascadeNode { Id = 3, ParentId = 2 };
        var secondChild = new RequiredCascadeNode { Id = 4, ParentId = 2 };
        var replacement = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(principal, dependent, firstChild, secondChild, replacement);
        context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
        var queued = false;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent) && args.NewState == EntityState.Detached)
            {
                queued = true;
            }
        };
        var callbacks = 0;

        void Reparent(EntityEntry entry)
        {
            if (queued && ReferenceEquals(entry.Entity, firstChild))
            {
                callbacks++;
                secondChild.Parent = replacement;
            }
        }

        if (detecting)
        {
            context.ChangeTracker.DetectingEntityChanges += (_, args) => Reparent(args.Entry);
        }
        else
        {
            context.ChangeTracker.DetectedEntityChanges += (_, args) => Reparent(args.Entry);
        }

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Detached, context.Entry(firstChild).State);
        Assert.Equal(EntityState.Added, context.Entry(secondChild).State);
        Assert.Same(replacement, secondChild.Parent);
        Assert.Equal(1000, secondChild.ParentId);
        Assert.Same(secondChild, Assert.Single(replacement.Children));
        Assert.Equal(2, context.SaveChanges());
    }

    [Fact]
    public void Queued_delete_fixup_leaves_an_unrelated_relationship_pending_until_full_detection()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        var child = new RequiredCascadeNode { Id = 3, ParentId = 2, LookupId = 100 };
        var originalLookup = new RequiredCascadeNode { Id = 100 };
        var replacementLookup = new RequiredCascadeNode { Id = 200 };
        var replacement = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(principal, dependent, child, originalLookup, replacementLookup, replacement);
        context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent) && args.NewState == EntityState.Detached)
            {
                child.Parent = replacement;
                child.Lookup = replacementLookup;
            }
        };

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        Assert.Equal(EntityState.Added, context.Entry(child).State);
        Assert.Same(replacement, child.Parent);
        Assert.Equal(1000, child.ParentId);
        Assert.Same(replacementLookup, child.Lookup);
        Assert.Equal(100, child.LookupId);
        var entry = context.Entry(child).GetInfrastructure();
        var lookupNavigation = entry.EntityType.FindNavigation(nameof(RequiredCascadeNode.Lookup))!;
        Assert.Same(originalLookup, entry.GetRelationshipSnapshotValue(lookupNavigation));

        context.ChangeTracker.DetectChanges();

        Assert.Equal(200, child.LookupId);
        Assert.Same(replacementLookup, entry.GetRelationshipSnapshotValue(lookupNavigation));
        Assert.Equal(4, context.SaveChanges());
    }

    [Theory]
    [InlineData(CascadeTiming.Immediate, 1)]
    [InlineData(CascadeTiming.Immediate, 8)]
    [InlineData(CascadeTiming.OnSaveChanges, 1)]
    [InlineData(CascadeTiming.OnSaveChanges, 8)]
    public void Queued_delete_fixup_preserves_fk_reparenting_to_an_untracked_principal(CascadeTiming timing, int dependentCount)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using (var seedContext = new RequiredCascadeContext(options))
        {
            seedContext.Add(new RequiredCascadeNode { Id = 1000 });
            seedContext.SaveChanges();
        }

        using var context = new RequiredCascadeContext(options);
        var nodes = Enumerable.Range(1, 2 + dependentCount)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id <= 2 ? id - 1 : 2 })
            .ToList();
        context.AddRange(nodes);
        context.ChangeTracker.CascadeDeleteTiming = timing;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, nodes[1])
                && args.NewState == EntityState.Detached)
            {
                foreach (var dependent in nodes.Skip(2))
                {
                    dependent.ParentId = 1000;
                }
            }
        };

        context.Remove(nodes[0]);

        Assert.All(
            nodes.Skip(2),
            dependent =>
            {
                Assert.Equal(EntityState.Added, context.Entry(dependent).State);
                Assert.Equal(1000, dependent.ParentId);
                Assert.Null(dependent.Parent);
            });
        Assert.DoesNotContain(context.ChangeTracker.Entries<RequiredCascadeNode>(), entry => entry.Entity.Id == 1000);
        Assert.Equal(dependentCount, context.SaveChanges());

        using var queryContext = new RequiredCascadeContext(options);
        Assert.Equal(
            Enumerable.Range(3, dependentCount).Append(1000),
            queryContext.Set<RequiredCascadeNode>().OrderBy(e => e.Id).Select(e => e.Id).ToList());
    }

    [Theory]
    [InlineData(CascadeTiming.Immediate)]
    [InlineData(CascadeTiming.OnSaveChanges)]
    public void Cascade_delete_preserves_dependents_of_a_tracked_principal_with_the_same_key(CascadeTiming timing)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        context.ChangeTracker.CascadeDeleteTiming = timing;
        var detachedPrincipal = new RequiredCascadeNode { Id = 1 };
        context.Add(detachedPrincipal);
        var detachedEntry = context.Entry(detachedPrincipal).GetInfrastructure();
        detachedEntry.SetEntityState(EntityState.Detached);

        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        context.Add(dependent);
        detachedPrincipal.Children.Add(dependent);

        GetStateManager(context).CascadeDelete(detachedEntry, force: false);

        Assert.Equal(EntityState.Detached, detachedEntry.EntityState);
        Assert.Equal(EntityState.Added, context.Entry(principal).State);
        Assert.Equal(EntityState.Added, context.Entry(dependent).State);
        Assert.Same(principal, dependent.Parent);
        Assert.Equal(principal.Id, dependent.ParentId);
        Assert.Equal(2, context.SaveChanges());
    }

    [Theory]
    [InlineData(CascadeTiming.Immediate)]
    [InlineData(CascadeTiming.OnSaveChanges)]
    public void Queued_delete_fixup_preserves_a_reattached_entry(CascadeTiming timing)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        var child = new RequiredCascadeNode { Id = 3, ParentId = dependent.Id, Parent = dependent };
        context.AddRange(principal, dependent, otherPrincipal);
        var detachedEntry = context.Entry(dependent).GetInfrastructure();
        context.ChangeTracker.CascadeDeleteTiming = timing;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent)
                && args.NewState == EntityState.Detached)
            {
                dependent.Parent = otherPrincipal;
                dependent.Children.Add(child);
                context.Add(dependent);
            }
        };

        context.Remove(principal);

        Assert.Same(otherPrincipal, dependent.Parent);
        Assert.Same(dependent, Assert.Single(otherPrincipal.Children));
        Assert.Equal(otherPrincipal.Id, dependent.ParentId);
        Assert.Same(dependent, child.Parent);
        Assert.Equal(dependent.Id, child.ParentId);
        Assert.Equal(EntityState.Detached, detachedEntry.EntityState);
        Assert.NotSame(detachedEntry, context.Entry(dependent).GetInfrastructure());
        Assert.Equal(EntityState.Added, context.Entry(dependent).State);
        Assert.Equal(EntityState.Added, context.Entry(child).State);
        Assert.Equal(3, context.SaveChanges());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Delete_fixup_recovers_detached_references_in_large_graphs(bool wide)
    {
        const int count = 2048;
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeWithoutInverseContext(options);
        var nodes = Enumerable.Range(1, count)
            .Select(id => new RequiredCascadeNode
            {
                Id = id,
                ParentId = wide && id > 2 ? 2 : id - 1
            })
            .ToList();
        var lookup = wide ? nodes[1] : new RequiredCascadeNode { Id = count + 1 };
        if (!wide)
        {
            context.Attach(lookup);
        }

        foreach (var node in wide ? nodes.Skip(2) : nodes)
        {
            node.Lookup = lookup;
        }

        context.AddRange(nodes);
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        if (!wide)
        {
            context.Entry(lookup).State = EntityState.Detached;
        }

        context.Remove(nodes[0]);

        Assert.Empty(context.ChangeTracker.Entries());
        foreach (var node in nodes)
        {
            Assert.Null(node.Parent);
            if (wide)
            {
                Assert.Null(node.Lookup);
            }
            else
            {
                Assert.Same(lookup, node.Lookup);
                Assert.Equal(lookup.Id, node.LookupId);
            }
        }
    }

    [Fact]
    public void Delete_fixup_clears_a_queued_self_reference()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        dependent.Lookup = dependent;
        context.AddRange(principal, dependent);

        context.Remove(principal);

        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Null(dependent.Lookup);
    }

    [Fact]
    public void Delete_fixup_rejects_conflicting_queued_tracking_identities()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        context.AddRange(principal, dependent);
        var retracked = false;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (!retracked
                && ReferenceEquals(args.Entry.Entity, dependent)
                && args.NewState == EntityState.Detached)
            {
                retracked = true;
                var newEntry = context.Entry(dependent);
                newEntry.State = EntityState.Added;
                newEntry.State = EntityState.Detached;
            }
        };

        Assert.Equal(CoreStrings.InvalidDbContext, Assert.Throws<InvalidOperationException>(() => context.Remove(principal)).Message);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(80, 32)]
    public void Queued_delete_fixup_preserves_references_to_previously_detached_principals(int count, int dependentIndex)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var lookup = new RequiredCascadeNode { Id = 1000 };
        context.Attach(lookup);
        var nodes = Enumerable.Range(1, count)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id - 1 })
            .ToList();
        nodes[dependentIndex].Lookup = lookup;
        context.AddRange(nodes);
        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
        context.Entry(lookup).State = EntityState.Detached;

        context.Remove(nodes[0]);

        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Same(lookup, nodes[dependentIndex].Lookup);
        Assert.Equal(lookup.Id, nodes[dependentIndex].LookupId);
    }

    [Fact]
    public void Delete_fixup_defers_descendant_work_until_after_nested_state_changed_callbacks()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var nodes = Enumerable.Range(1, 3)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id - 1 })
            .ToList();
        context.AddRange(nodes);

        for (var i = 1; i < nodes.Count; i++)
        {
            nodes[i].Parent = nodes[i - 1];
        }

        context.ChangeTracker.DetectChanges();

        var stateChanges = new List<int>();
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (args.NewState == EntityState.Detached)
            {
                var node = (RequiredCascadeNode)args.Entry.Entity;
                stateChanges.Add(node.Id);
                if (node.Id == 2)
                {
                    Assert.Equal(EntityState.Added, context.Entry(nodes[2]).State);
                }
            }
        };

        context.Remove(nodes[0]);

        Assert.Equal([2, 3, 1], stateChanges);
    }

    [Fact]
    public void Delete_fixup_state_changed_callback_can_prevent_navigationless_cascade()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        context.Add(principal);
        context.Add(dependent);
        dependent.Parent = principal;
        context.ChangeTracker.DetectChanges();

        var child = new CascadeChild { Id = 1, ParentId = dependent.Id };
        context.Add(child);
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent)
                && args.NewState == EntityState.Detached)
            {
                context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;
            }
        };

        context.Remove(principal);

        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Added, context.Entry(child).State);
    }

    [Fact]
    public void Delete_fixup_does_not_cascade_root_before_its_state_changed_callback()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var child = new CascadeChild { Id = 1, ParentId = 1 };
        context.AddRange(principal, child);
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, principal)
                && args.NewState == EntityState.Detached)
            {
                context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;
            }
        };

        context.Remove(principal);

        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Added, context.Entry(child).State);
    }

    [Fact]
    public void Delete_fixup_state_changed_callback_can_reparent_a_sibling()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var firstDependent = new RequiredCascadeNode { Id = 3, ParentId = 1 };
        var secondDependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        var otherPrincipal = new RequiredCascadeNode { Id = 4 };
        context.AddRange(principal, firstDependent, secondDependent, otherPrincipal);
        firstDependent.Parent = principal;
        secondDependent.Parent = principal;
        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, firstDependent)
                && args.NewState == EntityState.Detached)
            {
                Assert.Equal(EntityState.Added, context.Entry(secondDependent).State);
                secondDependent.Parent = otherPrincipal;
            }
        };

        context.Remove(principal);

        Assert.Equal(EntityState.Detached, context.Entry(firstDependent).State);
        Assert.Equal(EntityState.Added, context.Entry(secondDependent).State);
        Assert.Same(otherPrincipal, secondDependent.Parent);
        Assert.Equal(otherPrincipal.Id, secondDependent.ParentId);
    }

    [Fact]
    public void Delete_fixup_preserves_sibling_order_with_deferred_descendant_fixup()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var nodes = new[]
        {
            new RequiredCascadeNode { Id = 1 },
            new RequiredCascadeNode { Id = 2, ParentId = 1 },
            new RequiredCascadeNode { Id = 3, ParentId = 1 },
            new RequiredCascadeNode { Id = 4, ParentId = 2 },
            new RequiredCascadeNode { Id = 5, ParentId = 3 }
        };
        context.AddRange(nodes);
        nodes[1].Parent = nodes[0];
        nodes[2].Parent = nodes[0];
        nodes[3].Parent = nodes[1];
        nodes[4].Parent = nodes[2];
        context.ChangeTracker.DetectChanges();

        var detached = new List<int>();
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (args.NewState == EntityState.Detached)
            {
                detached.Add(((RequiredCascadeNode)args.Entry.Entity).Id);
            }
        };

        context.Remove(nodes[0]);

        Assert.Equal([2, 4, 3, 5, 1], detached);
    }

    [Fact]
    public void Delete_fixup_preserves_state_transition_order_per_entry()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        context.Add(principal);
        context.Attach(dependent);
        dependent.Parent = principal;
        context.ChangeTracker.DetectChanges();

        var stateChanges = new List<(EntityState OldState, EntityState NewState)>();
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent))
            {
                stateChanges.Add((args.OldState, args.NewState));
            }
        };

        context.Remove(principal);

        Assert.Equal(
            [(EntityState.Unchanged, EntityState.Modified), (EntityState.Modified, EntityState.Deleted)],
            stateChanges);
    }

    [Fact]
    public void Delete_fixup_cascades_through_navigationless_added_dependents()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        context.Add(principal);
        context.Add(dependent);
        dependent.Parent = principal;
        context.ChangeTracker.DetectChanges();

        var child = new CascadeChild { Id = 1, ParentId = dependent.Id };
        context.Add(child);

        context.Remove(principal);

        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Detached, context.Entry(child).State);
        context.SaveChanges();
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(CascadeTiming.Immediate, CascadeTiming.Immediate, false)]
    [InlineData(CascadeTiming.Immediate, CascadeTiming.OnSaveChanges, false)]
    [InlineData(CascadeTiming.Immediate, CascadeTiming.Never, false)]
    [InlineData(CascadeTiming.OnSaveChanges, CascadeTiming.OnSaveChanges, false)]
    [InlineData(CascadeTiming.OnSaveChanges, CascadeTiming.Immediate, false)]
    [InlineData(CascadeTiming.Never, CascadeTiming.Never, false)]
    [InlineData(CascadeTiming.Never, CascadeTiming.Immediate, false)]
    [InlineData(CascadeTiming.Immediate, CascadeTiming.Never, true)]
    public void Delete_fixup_cascades_mixed_descendants_using_callback_timing(
        CascadeTiming? initialTiming, CascadeTiming? callbackTiming, bool changeInGrandchild)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;
        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        var grandchild = new RequiredCascadeNode { Id = 3, Parent = dependent };
        var identifying = new IdentifyingCascadeNode { ParentId = 3, Parent = grandchild };
        var unidirectional = new IdentifyingCascadeNavigationLeaf { Id = 10, NodeId = 3, Node = identifying };
        var firstNavigationless = new CascadeChild { Id = 11, ParentId = 2 };
        var secondNavigationless = new CascadeChild { Id = 12, ParentId = 3 };
        var identifyingNavigationless = new IdentifyingCascadeLeaf { Id = 13, NodeId = 3 };
        context.AddRange(
            principal, dependent, grandchild, identifying, unidirectional,
            firstNavigationless, secondNavigationless, identifyingNavigationless);
        if (initialTiming.HasValue)
        {
            context.ChangeTracker.CascadeDeleteTiming = initialTiming.Value;
        }

        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, changeInGrandchild ? grandchild : dependent)
                && args.NewState == EntityState.Detached)
            {
                callbacks++;
                if (callbackTiming.HasValue)
                {
                    context.ChangeTracker.CascadeDeleteTiming = callbackTiming.Value;
                }
            }
        };

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        var finalTiming = callbackTiming ?? initialTiming ?? CascadeTiming.Immediate;
        var navigationlessState = finalTiming == CascadeTiming.Immediate ? EntityState.Detached : EntityState.Added;
        Assert.Equal(1, callbacks);
        Assert.Equal(finalTiming, context.ChangeTracker.CascadeDeleteTiming);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Detached, context.Entry(grandchild).State);
        Assert.Equal(EntityState.Detached, context.Entry(identifying).State);
        Assert.Equal(EntityState.Detached, context.Entry(unidirectional).State);
        Assert.Null(dependent.Parent);
        Assert.Null(grandchild.Parent);
        Assert.Null(identifying.Parent);
        Assert.Null(unidirectional.Node);
        Assert.Equal(navigationlessState, context.Entry(firstNavigationless).State);
        Assert.Equal(navigationlessState, context.Entry(secondNavigationless).State);
        Assert.Equal(navigationlessState, context.Entry(identifyingNavigationless).State);
        Assert.Equal(2, firstNavigationless.ParentId);
        Assert.Equal(3, secondNavigationless.ParentId);
        Assert.Equal(3, identifyingNavigationless.NodeId);
        if (finalTiming == CascadeTiming.Immediate)
        {
            Assert.Empty(context.ChangeTracker.Entries());
            Assert.Equal(0, context.SaveChanges());
        }
        else
        {
            Assert.Equal(
                new object[] { firstNavigationless, secondNavigationless, identifyingNavigationless }.ToHashSet(),
                context.ChangeTracker.Entries().Select(e => e.Entity).ToHashSet());
        }
    }

    [Fact]
    public void Delete_fixup_detaches_added_descendants_before_their_parents_automatic_cascade()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ReplaceService<IStateManager, CascadeBoundaryStateManager>()
            .Options;
        using var context = new RequiredCascadeContext(options);
        var nodes = Enumerable.Range(1, 4)
            .Select(id => new RequiredCascadeNode { Id = id, ParentId = id - 1 })
            .ToArray();
        context.AddRange(nodes);
        var entries = nodes.Select(node => context.Entry(node).GetInfrastructure()).ToArray();
        var stateManager = (CascadeBoundaryStateManager)GetStateManager(context);
        stateManager.EntryToObserve = entries[1];
        stateManager.Descendants = entries[2..];
        Assert.All(entries, entry => Assert.Equal(EntityState.Added, entry.EntityState));
        Assert.Same(nodes[1], nodes[2].Parent);
        Assert.Same(nodes[2], nodes[3].Parent);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
        Assert.IsType<ChangeDetector>(context.GetService<IChangeDetector>());

        context.Remove(nodes[0]);

        var observation = Assert.Single(stateManager.Observations);
        Assert.Equal(EntityState.Detached, observation.EntryState);
        Assert.False(observation.Force);
        Assert.Equal([EntityState.Detached, EntityState.Detached], observation.DescendantStates);
        Assert.All(entries, entry => Assert.Equal(EntityState.Detached, entry.EntityState));
        Assert.All(nodes.Skip(1), node => Assert.Null(node.Parent));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Delete_fixup_preserves_navigationless_descendants_after_identity_replacement(bool sameInstance, bool changeKey)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;
        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        var navigationless = new CascadeChild { Id = 11, ParentId = 2 };
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(principal, dependent, navigationless, otherPrincipal);
        var oldEntry = context.Entry(dependent).GetInfrastructure();
        var navigationlessEntry = context.Entry(navigationless).GetInfrastructure();
        var replacement = dependent;
        var replacementId = changeKey ? 20 : 2;
        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent)
                && args.NewState == EntityState.Detached)
            {
                callbacks++;
                replacement = sameInstance ? dependent : new RequiredCascadeNode { Id = 2 };
                replacement.Id = replacementId;
                replacement.Parent = otherPrincipal;
                context.Add(replacement);
                if (changeKey)
                {
                    context.Entry(navigationless).Property(e => e.ParentId).CurrentValue = replacementId;
                }
            }
        };

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        var replacementEntry = context.Entry(replacement).GetInfrastructure();
        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, oldEntry.EntityState);
        Assert.NotSame(oldEntry, replacementEntry);
        Assert.Equal(EntityState.Added, replacementEntry.EntityState);
        Assert.Equal(EntityState.Added, navigationlessEntry.EntityState);
        Assert.Same(otherPrincipal, replacement.Parent);
        Assert.Equal(1000, replacement.ParentId);
        Assert.Same(replacement, Assert.Single(otherPrincipal.Children));
        Assert.Equal(replacementId, navigationless.ParentId);
        Assert.Same(
            replacementEntry,
            GetStateManager(context).FindPrincipal(navigationlessEntry, navigationlessEntry.EntityType.GetForeignKeys().Single()));
        Assert.Equal(3, context.SaveChanges());
    }

    [Fact]
    public void Delete_fixup_preserves_an_active_ancestor_reattached_from_a_descendant_callback()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;
        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        var grandchild = new RequiredCascadeNode { Id = 3, Parent = dependent };
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(principal, dependent, grandchild, otherPrincipal);
        var oldDependentEntry = context.Entry(dependent).GetInfrastructure();
        var oldGrandchildEntry = context.Entry(grandchild).GetInfrastructure();
        var otherPrincipalEntry = context.Entry(otherPrincipal).GetInfrastructure();
        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, grandchild)
                && args.NewState == EntityState.Detached)
            {
                callbacks++;
                dependent.Parent = otherPrincipal;
                context.Add(dependent);
                Assert.Same(otherPrincipal, dependent.Parent);
                Assert.Same(dependent, grandchild.Parent);
            }
        };

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        var dependentEntry = context.Entry(dependent).GetInfrastructure();
        var grandchildEntry = context.Entry(grandchild).GetInfrastructure();
        var foreignKey = dependentEntry.EntityType.FindNavigation(nameof(RequiredCascadeNode.Parent))!.ForeignKey;
        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, oldDependentEntry.EntityState);
        Assert.Equal(EntityState.Detached, oldGrandchildEntry.EntityState);
        Assert.NotSame(oldDependentEntry, dependentEntry);
        Assert.NotSame(oldGrandchildEntry, grandchildEntry);
        Assert.Equal(EntityState.Added, dependentEntry.EntityState);
        Assert.Equal(EntityState.Added, grandchildEntry.EntityState);
        Assert.Equal(EntityState.Added, otherPrincipalEntry.EntityState);
        Assert.Same(otherPrincipal, dependent.Parent);
        Assert.Same(dependent, grandchild.Parent);
        Assert.Same(dependent, Assert.Single(otherPrincipal.Children));
        Assert.Same(grandchild, Assert.Single(dependent.Children));
        Assert.Equal(1000, dependent.ParentId);
        Assert.Equal(2, grandchild.ParentId);
        Assert.Same(otherPrincipalEntry, GetStateManager(context).FindPrincipal(dependentEntry, foreignKey));
        Assert.Same(dependentEntry, GetStateManager(context).FindPrincipal(grandchildEntry, foreignKey));
        Assert.Equal(3, context.SaveChanges());
    }

    [Fact]
    public void Delete_fixup_preserves_a_cached_entry_reattached_in_its_detached_callback()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;
        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        var grandchild = new RequiredCascadeNode { Id = 3, Parent = dependent };
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        context.AddRange(principal, dependent, grandchild, otherPrincipal);
        var cachedEntry = context.Entry(dependent);
        var internalEntry = cachedEntry.GetInfrastructure();
        var grandchildEntry = context.Entry(grandchild).GetInfrastructure();
        var otherPrincipalEntry = context.Entry(otherPrincipal).GetInfrastructure();
        var foreignKey = internalEntry.EntityType.FindNavigation(nameof(RequiredCascadeNode.Parent))!.ForeignKey;
        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent)
                && args.NewState == EntityState.Detached)
            {
                callbacks++;
                dependent.Parent = otherPrincipal;
                cachedEntry.Property(e => e.ParentId).CurrentValue = otherPrincipal.Id;
                cachedEntry.State = EntityState.Added;
            }
        };

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Same(internalEntry, context.Entry(dependent).GetInfrastructure());
        Assert.Equal(EntityState.Added, internalEntry.EntityState);
        Assert.Equal(EntityState.Added, grandchildEntry.EntityState);
        Assert.Equal(EntityState.Added, otherPrincipalEntry.EntityState);
        Assert.Same(otherPrincipal, dependent.Parent);
        Assert.Same(dependent, grandchild.Parent);
        Assert.Same(dependent, Assert.Single(otherPrincipal.Children));
        Assert.Same(grandchild, Assert.Single(dependent.Children));
        Assert.Equal(1000, dependent.ParentId);
        Assert.Equal(2, grandchild.ParentId);
        Assert.Same(otherPrincipalEntry, GetStateManager(context).FindPrincipal(internalEntry, foreignKey));
        Assert.Same(internalEntry, GetStateManager(context).FindPrincipal(grandchildEntry, foreignKey));
        Assert.Equal(3, context.SaveChanges());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Delete_fixup_preserves_navigationless_reparenting_from_observable_callbacks(bool diagnostic)
    {
        using var services = new ServiceCollection()
            .AddEntityFrameworkInMemoryDatabase()
            .BuildServiceProvider(validateScopes: true);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        var navigationless = new CascadeChild { Id = 11, ParentId = 2 };
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        var callbacks = 0;
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(services)
            .LogTo(
                (eventId, _) => diagnostic && eventId == CoreEventId.StateChanged,
                eventData =>
                {
                    if (eventData is StateChangedEventData { NewState: EntityState.Detached } changed
                        && ReferenceEquals(changed.EntityEntry.Entity, dependent))
                    {
                        callbacks++;
                        navigationless.ParentId = otherPrincipal.Id;
                    }
                })
            .Options;
        using var context = new RequiredCascadeContext(options);
        context.AddRange(principal, dependent, navigationless, otherPrincipal);
        var navigationlessEntry = context.Entry(navigationless).GetInfrastructure();
        var otherPrincipalEntry = context.Entry(otherPrincipal).GetInfrastructure();
        if (!diagnostic)
        {
            var armed = false;
            context.ChangeTracker.StateChanged += (_, args) =>
            {
                if (ReferenceEquals(args.Entry.Entity, dependent)
                    && args.NewState == EntityState.Detached)
                {
                    armed = true;
                }
            };
            var property = (RuntimeProperty)navigationlessEntry.EntityType.FindProperty(nameof(CascadeChild.ParentId))!;
            property.SetGetter<CascadeChild, int>(
                entity =>
                {
                    if (armed && ReferenceEquals(entity, navigationless))
                    {
                        armed = false;
                        callbacks++;
                        entity.ParentId = otherPrincipal.Id;
                    }

                    return entity.ParentId;
                },
                entity => entity.ParentId == 0);
        }

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Added, navigationlessEntry.EntityState);
        Assert.Equal(EntityState.Added, otherPrincipalEntry.EntityState);
        Assert.Equal(1000, navigationless.ParentId);
        Assert.Same(
            otherPrincipalEntry,
            GetStateManager(context).FindPrincipal(navigationlessEntry, navigationlessEntry.EntityType.GetForeignKeys().Single()));
        Assert.Equal(2, context.SaveChanges());
        using var queryContext = new RequiredCascadeContext(options);
        Assert.Equal(1000, queryContext.Set<CascadeChild>().Single().ParentId);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Delete_fixup_keeps_reentrant_explicit_cascades_synchronous(bool force)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;
        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, Parent = principal };
        var grandchild = new RequiredCascadeNode { Id = 3, Parent = dependent };
        var navigationless = new CascadeChild { Id = 11, ParentId = 2 };
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        var otherNavigationless = new CascadeChild { Id = 12, ParentId = 1000 };
        context.AddRange(principal, dependent, grandchild, navigationless, otherPrincipal, otherNavigationless);
        var dependentEntry = context.Entry(dependent).GetInfrastructure();
        var grandchildEntry = context.Entry(grandchild).GetInfrastructure();
        var navigationlessEntry = context.Entry(navigationless).GetInfrastructure();
        var otherNavigationlessEntry = context.Entry(otherNavigationless).GetInfrastructure();
        var callbacks = 0;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent)
                && args.NewState == EntityState.Detached)
            {
                callbacks++;
                Assert.Equal(EntityState.Added, grandchildEntry.EntityState);
                context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Never;

                GetStateManager(context).CascadeDelete(dependentEntry, force);

                Assert.Equal(force ? EntityState.Detached : EntityState.Added, navigationlessEntry.EntityState);
                Assert.Equal(force ? EntityState.Detached : EntityState.Added, grandchildEntry.EntityState);
                context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Immediate;

                context.Remove(otherPrincipal);

                Assert.Equal(EntityState.Detached, otherNavigationlessEntry.EntityState);
            }
        };

        context.Remove(principal);
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        Assert.Equal(1, callbacks);
        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, dependentEntry.EntityState);
        Assert.Equal(EntityState.Detached, grandchildEntry.EntityState);
        Assert.Equal(EntityState.Detached, navigationlessEntry.EntityState);
        Assert.Equal(EntityState.Detached, context.Entry(otherPrincipal).State);
        Assert.Equal(EntityState.Detached, otherNavigationlessEntry.EntityState);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(0, context.SaveChanges());
    }

    [Fact]
    public void Delete_fixup_cascades_through_identifying_added_dependents()
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new IdentifyingCascadeNode { ParentId = 1 };
        context.Add(principal);
        context.Add(dependent);
        dependent.Parent = principal;
        context.ChangeTracker.DetectChanges();

        var child = new IdentifyingCascadeLeaf { Id = 1, NodeId = dependent.ParentId };
        context.Add(child);

        context.Remove(principal);

        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Detached, context.Entry(child).State);
        Assert.Null(dependent.Parent);
        context.SaveChanges();
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(CascadeTiming.Immediate)]
    [InlineData(CascadeTiming.OnSaveChanges)]
    public void Identifying_delete_fixup_preserves_navigation_reparenting(CascadeTiming timing)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new IdentifyingCascadeNode { ParentId = principal.Id, Parent = principal };
        var child = new IdentifyingCascadeNavigationLeaf { Id = 1, NodeId = dependent.ParentId, Node = dependent };
        var otherPrincipal = new RequiredCascadeNode { Id = 1000 };
        var otherDependent = new IdentifyingCascadeNode { ParentId = otherPrincipal.Id, Parent = otherPrincipal };
        context.AddRange(principal, dependent, child, otherPrincipal, otherDependent);
        context.ChangeTracker.CascadeDeleteTiming = timing;
        context.ChangeTracker.StateChanged += (_, args) =>
        {
            if (ReferenceEquals(args.Entry.Entity, dependent)
                && args.NewState == EntityState.Detached)
            {
                child.Node = otherDependent;
            }
        };

        context.Remove(principal);

        Assert.Equal(EntityState.Detached, context.Entry(principal).State);
        Assert.Equal(EntityState.Detached, context.Entry(dependent).State);
        Assert.Equal(EntityState.Added, context.Entry(child).State);
        Assert.Same(otherDependent, child.Node);
        Assert.Equal(otherDependent.ParentId, child.NodeId);
        Assert.Equal(3, context.SaveChanges());

        using var queryContext = new RequiredCascadeContext(options);
        Assert.Equal(otherDependent.ParentId, queryContext.Set<IdentifyingCascadeNavigationLeaf>().Single().NodeId);
    }

    [Theory, InlineData(EntityState.Added), InlineData(EntityState.Unchanged)]
    public void Relationship_detection_of_a_severed_required_reference_cascades_the_orphan(EntityState initialState)
    {
        var options = new DbContextOptionsBuilder<RequiredCascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

        using var context = new RequiredCascadeContext(options);
        var principal = new RequiredCascadeNode { Id = 1 };
        var dependent = new RequiredCascadeNode { Id = 2, ParentId = 1 };
        var child = new RequiredCascadeNode { Id = 3, ParentId = 2 };
        if (initialState == EntityState.Added)
        {
            context.AddRange(principal, dependent, child);
        }
        else
        {
            context.AttachRange(principal, dependent, child);
        }

        var principalEntry = context.Entry(principal).GetInfrastructure();
        var dependentEntry = context.Entry(dependent).GetInfrastructure();
        var childEntry = context.Entry(child).GetInfrastructure();
        var foreignKey = dependentEntry.EntityType.FindNavigation(nameof(RequiredCascadeNode.Parent))!.ForeignKey;
        dependent.Parent = null;

        context.GetService<IChangeDetector>().DetectRelationshipChanges(dependentEntry, foreignKey);

        Assert.Null(dependent.Parent);
        Assert.Empty(principal.Children);
        Assert.Equal(initialState, principalEntry.EntityState);
        Assert.Equal(initialState == EntityState.Added ? EntityState.Detached : EntityState.Deleted, dependentEntry.EntityState);
        Assert.Equal(initialState == EntityState.Added ? EntityState.Detached : EntityState.Deleted, childEntry.EntityState);
    }

    private static DbContextOptions<CascadeContext> CreateCascadeOptions()
        => new DbContextOptionsBuilder<CascadeContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
            .Options;

    private static List<CascadeNode> TrackCascadeChain(CascadeContext context, int start, int count)
    {
        var nodes = Enumerable.Range(start, count)
            .Select(i => new CascadeNode { Id = i, ParentId = i == start ? null : i - 1 })
            .ToList();
        foreach (var node in nodes)
        {
            context.Attach(node);
        }

        return nodes;
    }

    private class CascadeContext(DbContextOptions<CascadeContext> options) : DbContext(options)
    {
        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<CascadeNode>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne<CascadeNode>().WithMany(e => e.Children).HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<CascadeLeaf>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne<CascadeNode>().WithMany().HasForeignKey(e => e.NodeId).OnDelete(DeleteBehavior.ClientSetNull);
            });
        }
    }

    private class CascadeWithoutNavigationContext(DbContextOptions<CascadeWithoutNavigationContext> options) : DbContext(options)
    {
        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<CascadeNode>(b =>
            {
                b.Ignore(e => e.Children);
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne<CascadeNode>().WithMany().HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.Cascade);
            });
        }
    }

    private class CascadeNode
    {
        public int Id { get; set; }
        public int? ParentId { get; set; }
        public List<CascadeNode> Children { get; } = [];
    }

    private class CascadeBoundaryStateManager(StateManagerDependencies dependencies) : StateManager(dependencies)
    {
        public InternalEntityEntry? EntryToObserve { get; set; }
        public IReadOnlyList<InternalEntityEntry> Descendants { get; set; } = [];
        public List<(EntityState EntryState, bool Force, EntityState[] DescendantStates)> Observations { get; } = [];

        public override void CascadeDelete(InternalEntityEntry entry, bool force, IEnumerable<IForeignKey>? foreignKeys = null)
        {
            if (ReferenceEquals(entry, EntryToObserve))
            {
                Observations.Add((entry.EntityState, force, Descendants.Select(descendant => descendant.EntityState).ToArray()));
            }

            base.CascadeDelete(entry, force, foreignKeys);
        }
    }

    private class SnapshotStateManager(StateManagerDependencies dependencies) : StateManager(dependencies)
    {
        public IUpdateEntry? Principal { get; set; }
        public IForeignKey? ForeignKey { get; set; }
        public IEnumerable<IUpdateEntry>? Dependents { get; set; }

        public override IEnumerable<IUpdateEntry>? GetDependentsFromNavigation(IUpdateEntry principalEntry, IForeignKey foreignKey)
            => ReferenceEquals(principalEntry, Principal) && ReferenceEquals(foreignKey, ForeignKey)
                ? Dependents
                : base.GetDependentsFromNavigation(principalEntry, foreignKey);
    }

    private class ThrowingDependentEnumerable(IReadOnlyList<IUpdateEntry> entries, bool throwFromCurrent)
        : IEnumerable<IUpdateEntry>, IEnumerator<IUpdateEntry>
    {
        private int _index = -1;

        public int Enumerations { get; private set; }
        public int Disposals { get; private set; }

        public IUpdateEntry Current
            => throwFromCurrent && _index == 1
                ? throw new InvalidOperationException("Dependent snapshot Current failed.")
                : entries[_index];

        object IEnumerator.Current
            => Current;

        public IEnumerator<IUpdateEntry> GetEnumerator()
        {
            Assert.Equal(1, ++Enumerations);
            return this;
        }

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();

        public bool MoveNext()
        {
            if (!throwFromCurrent && _index == 0)
            {
                throw new InvalidOperationException("Dependent snapshot MoveNext failed.");
            }

            return ++_index < entries.Count;
        }

        public void Reset()
            => throw new NotSupportedException();

        public void Dispose()
            => Disposals++;
    }

    private static List<DisposeTrackingFixupEnumerator> TrackSuspendedDeleteFixupEnumerators(NavigationFixer fixer)
    {
        var worklist = typeof(NavigationFixer)
            .GetField("_deleteFixupEntries", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(fixer)!;
        var indexer = worklist.GetType().GetProperty("Item", [typeof(int)])!;
        var workItems = ((IEnumerable)worklist).Cast<object>()
            .Select(pair => pair.GetType().GetProperty("Value")!.GetValue(pair)!)
            .ToArray();
        List<DisposeTrackingFixupEnumerator> enumerators = [];
        for (var index = 0; index < workItems.Length; index++)
        {
            var workItem = workItems[index];
            var fixupProperty = workItem.GetType().GetProperty("Fixup")!;
            if (fixupProperty.GetValue(workItem) is IEnumerator<bool> fixup)
            {
                var enumerator = new DisposeTrackingFixupEnumerator(fixup);
                enumerators.Add(enumerator);
                fixupProperty.SetValue(workItem, enumerator);
                indexer.SetValue(worklist, workItem, [index]);
            }
        }

        return enumerators;
    }

    private class DisposeTrackingFixupEnumerator(IEnumerator<bool> inner) : IEnumerator<bool>
    {
        public int Disposals { get; private set; }

        public bool Current
            => inner.Current;

        object IEnumerator.Current
            => Current;

        public bool MoveNext()
            => inner.MoveNext();

        public void Reset()
            => inner.Reset();

        public void Dispose()
        {
            Disposals++;
            inner.Dispose();
        }
    }

    private class CascadeLeaf
    {
        public int Id { get; set; }
        public int? NodeId { get; set; }
    }

    private class RequiredCascadeContext(DbContextOptions<RequiredCascadeContext> options) : DbContext(options)
    {
        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<RequiredCascadeNode>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne(e => e.Parent).WithMany(e => e.Children)
                    .HasForeignKey(e => e.ParentId).IsRequired().OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.Lookup).WithMany()
                    .HasForeignKey(e => e.LookupId).OnDelete(DeleteBehavior.ClientSetNull);
            });
            modelBuilder.Entity<CascadeChild>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne<RequiredCascadeNode>().WithMany().HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<IdentifyingCascadeNode>(b =>
            {
                b.HasKey(e => e.ParentId);
                b.HasOne(e => e.Parent).WithOne().HasForeignKey<IdentifyingCascadeNode>(e => e.ParentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<IdentifyingCascadeLeaf>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne<IdentifyingCascadeNode>().WithMany().HasForeignKey(e => e.NodeId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<IdentifyingCascadeNavigationLeaf>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne(e => e.Node).WithMany().HasForeignKey(e => e.NodeId).OnDelete(DeleteBehavior.Cascade);
            });
        }
    }

    private class RequiredCascadeNode
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public RequiredCascadeNode? Parent { get; set; }
        public int? LookupId { get; set; }
        public RequiredCascadeNode? Lookup { get; set; }
        public List<RequiredCascadeNode> Children { get; } = [];
    }

    private class RequiredCascadeWithoutInverseContext(DbContextOptions<RequiredCascadeContext> options)
        : RequiredCascadeContext(options)
    {
        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<RequiredCascadeNode>(b =>
            {
                b.Ignore(e => e.Children);
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasOne(e => e.Parent).WithMany().HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.Lookup).WithMany().HasForeignKey(e => e.LookupId).OnDelete(DeleteBehavior.ClientSetNull);
            });
    }

    private class CascadeChild
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
    }

    private class IdentifyingCascadeNode
    {
        public int ParentId { get; set; }
        public RequiredCascadeNode? Parent { get; set; }
    }

    private class IdentifyingCascadeLeaf
    {
        public int Id { get; set; }
        public int NodeId { get; set; }
    }

    private class IdentifyingCascadeNavigationLeaf
    {
        public int Id { get; set; }
        public int NodeId { get; set; }
        public IdentifyingCascadeNode? Node { get; set; }
    }

    [Fact]
    public void Can_get_existing_entry_if_entity_is_already_tracked_otherwise_new_entry()
    {
        var stateManager = CreateStateManager(BuildModel());
        var category = new Category { Id = 1, PrincipalId = 777 };

        var entry = stateManager.GetOrCreateEntry(category);

        stateManager.StartTracking(entry);

        var entry2 = stateManager.GetOrCreateEntry(category);

        Assert.Same(entry, entry2);
        Assert.Equal(EntityState.Detached, entry.EntityState);
    }

    [Fact]
    public void Identity_conflict_throws_for_primary_key()
    {
        using var context = new IdentityConflictContext();
        context.Attach(
            new SingleKey { Id = 77, AlternateId = 66 });

        Assert.Equal(
            CoreStrings.IdentityConflict("SingleKey", "{'Id'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 77, AlternateId = 67 })).Message);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Identity_conflict_can_be_resolved(bool copy)
    {
        using var context = new IdentityConflictContext(
            copy
                ? new UpdatingIdentityResolutionInterceptor()
                : new IgnoringIdentityResolutionInterceptor());

        var entity = new SingleKey
        {
            Id = 77,
            AlternateId = 66,
            Value = "Existing"
        };
        context.Attach(entity);
        context.Attach(
            new SingleKey
            {
                Id = 77,
                AlternateId = 66,
                Value = "New"
            });

        Assert.Single(context.ChangeTracker.Entries());
        Assert.Equal(copy ? EntityState.Modified : EntityState.Unchanged, context.Entry(entity).State);
        Assert.Equal(copy ? "New" : "Existing", entity.Value);
    }

    [Fact]
    public void Resolving_identity_conflict_for_primary_key_cannot_change_alternate_key()
    {
        using var context = new IdentityConflictContext(new NaiveCopyingIdentityResolutionInterceptor());

        context.Attach(new SingleKey { Id = 77, AlternateId = 66 });

        Assert.Equal(
            CoreStrings.KeyReadOnly(nameof(SingleKey.AlternateId), nameof(SingleKey)),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 77, AlternateId = 67 })).Message);
    }

    [Fact]
    public void Resolving_identity_conflict_for_primary_key_throws_if_alternate_key_changes()
    {
        using var context = new IdentityConflictContext(new IgnoringIdentityResolutionInterceptor());

        context.Attach(new SingleKey { Id = 77, AlternateId = 66 });

        Assert.Equal(
            CoreStrings.IdentityConflict("SingleKey", "{'Id'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 77, AlternateId = 67 })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_alternate_key()
    {
        using var context = new IdentityConflictContext();
        context.Attach(
            new SingleKey { Id = 77, AlternateId = 66 });

        Assert.Equal(
            CoreStrings.IdentityConflict("SingleKey", "{'AlternateId'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 78, AlternateId = 66 })).Message);
    }

    [Fact]
    public void Resolving_identity_conflict_for_alternate_key_cannot_change_primary_key()
    {
        using var context = new IdentityConflictContext(new NaiveCopyingIdentityResolutionInterceptor());

        context.Attach(new SingleKey { Id = 77, AlternateId = 66 });
        Assert.Equal(
            CoreStrings.KeyReadOnly(nameof(SingleKey.Id), nameof(SingleKey)),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 78, AlternateId = 66 })).Message);
    }

    private class NaiveCopyingIdentityResolutionInterceptor : IIdentityResolutionInterceptor
    {
        public void UpdateTrackedInstance(IdentityResolutionInterceptionData interceptionData, EntityEntry existingEntry, object newEntity)
            => existingEntry.CurrentValues.SetValues(newEntity);
    }

    [Fact]
    public void Resolving_identity_conflict_for_alternate_key_throws_if_primary_key_changes()
    {
        using var context = new IdentityConflictContext(new IgnoringIdentityResolutionInterceptor());

        context.Attach(new SingleKey { Id = 77, AlternateId = 66 });
        Assert.Equal(
            CoreStrings.IdentityConflict("SingleKey", "{'AlternateId'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 78, AlternateId = 66 })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_owned_primary_key()
    {
        using var context = new IdentityConflictContext();
        context.Attach(
            new SingleKey
            {
                Id = 77,
                AlternateId = 66,
                Owned = new SingleKeyOwned()
            });

        var duplicateOwned = new SingleKeyOwned();
        context.Entry(duplicateOwned).Property("SingleKeyId").CurrentValue = 77;

        Assert.Equal(
            CoreStrings.IdentityConflictOwned("SingleKeyOwned", "{'SingleKeyId'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey
                {
                    Id = 78,
                    AlternateId = 67,
                    Owned = duplicateOwned
                })).Message);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Identity_conflict_can_be_resolved_for_owned(bool copy)
    {
        using var context = new IdentityConflictContext(
            copy
                ? new UpdatingIdentityResolutionInterceptor()
                : new IgnoringIdentityResolutionInterceptor());

        var owned = new SingleKeyOwned { Value = "Existing" };
        context.Attach(
            new SingleKey
            {
                Id = 77,
                AlternateId = 66,
                Owned = owned
            });

        var duplicateOwned = new SingleKeyOwned { Value = "New" };
        context.Entry(duplicateOwned).Property("SingleKeyId").CurrentValue = 77;

        context.Attach(
            new SingleKey
            {
                Id = 78,
                AlternateId = 67,
                Owned = duplicateOwned
            });

        Assert.Equal(3, context.ChangeTracker.Entries().Count());
        Assert.Equal(copy ? EntityState.Modified : EntityState.Unchanged, context.Entry(owned).State);
        Assert.Equal(copy ? "New" : "Existing", owned.Value);
    }

    [Fact]
    public void Identity_conflict_throws_for_composite_primary_key()
    {
        using var context = new IdentityConflictContext();
        context.Attach(
            new CompositeKey
            {
                Id1 = 77,
                Id2 = 78,
                AlternateId1 = 66,
                AlternateId2 = 67
            });

        Assert.Equal(
            CoreStrings.IdentityConflict("CompositeKey", "{'Id1', 'Id2'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 77,
                    Id2 = 78,
                    AlternateId1 = 66,
                    AlternateId2 = 68
                })).Message);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Identity_conflict_can_be_resolved_for_composite_primary_key(bool copy)
    {
        using var context = new IdentityConflictContext(
            copy
                ? new UpdatingIdentityResolutionInterceptor()
                : new IgnoringIdentityResolutionInterceptor());

        var entity = new CompositeKey
        {
            Id1 = 77,
            Id2 = 78,
            AlternateId1 = 66,
            AlternateId2 = 67,
            Value = "Existing"
        };
        context.Attach(entity);
        context.Attach(
            new CompositeKey
            {
                Id1 = 77,
                Id2 = 78,
                AlternateId1 = 66,
                AlternateId2 = 67,
                Value = "New"
            });

        Assert.Single(context.ChangeTracker.Entries());
        Assert.Equal(copy ? EntityState.Modified : EntityState.Unchanged, context.Entry(entity).State);
        Assert.Equal(copy ? "New" : "Existing", entity.Value);
    }

    [Fact]
    public void Identity_conflict_throws_for_composite_alternate_key()
    {
        using var context = new IdentityConflictContext();
        context.Attach(
            new CompositeKey
            {
                Id1 = 77,
                Id2 = 78,
                AlternateId1 = 66,
                AlternateId2 = 67
            });

        Assert.Equal(
            CoreStrings.IdentityConflict("CompositeKey", "{'AlternateId1', 'AlternateId2'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 77,
                    Id2 = 79,
                    AlternateId1 = 66,
                    AlternateId2 = 67
                })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_owned_composite_primary_key()
    {
        using var context = new IdentityConflictContext();
        context.Attach(
            new CompositeKey
            {
                Id1 = 77,
                Id2 = 78,
                AlternateId1 = 66,
                AlternateId2 = 67,
                Owned = new CompositeKeyOwned()
            });

        var duplicateOwned = new CompositeKeyOwned();
        context.Entry(duplicateOwned).Property("CompositeKeyId1").CurrentValue = 77;
        context.Entry(duplicateOwned).Property("CompositeKeyId2").CurrentValue = 78;

        Assert.Equal(
            CoreStrings.IdentityConflictOwned("CompositeKeyOwned", "{'CompositeKeyId1', 'CompositeKeyId2'}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 177,
                    Id2 = 178,
                    AlternateId1 = 166,
                    AlternateId2 = 168,
                    Owned = duplicateOwned
                })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_primary_key_values_logged()
    {
        using var context = new SensitiveIdentityConflictContext();
        context.Attach(
            new SingleKey { Id = 77, AlternateId = 66 });

        Assert.Equal(
            CoreStrings.IdentityConflictSensitive("SingleKey", "{Id: 77}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 77, AlternateId = 67 })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_alternate_key_values_logged()
    {
        using var context = new SensitiveIdentityConflictContext();
        context.Attach(
            new SingleKey { Id = 77, AlternateId = 66 });

        Assert.Equal(
            CoreStrings.IdentityConflictSensitive("SingleKey", "{AlternateId: 66}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 78, AlternateId = 66 })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_owned_primary_keylogged()
    {
        using var context = new SensitiveIdentityConflictContext();
        context.Attach(
            new SingleKey
            {
                Id = 77,
                AlternateId = 66,
                Owned = new SingleKeyOwned()
            });

        var duplicateOwned = new SingleKeyOwned();
        context.Entry(duplicateOwned).Property("SingleKeyId").CurrentValue = 77;

        Assert.Equal(
            CoreStrings.IdentityConflictOwnedSensitive("SingleKeyOwned", "{SingleKeyId: 77}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey
                {
                    Id = 78,
                    AlternateId = 67,
                    Owned = duplicateOwned
                })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_composite_primary_key_values_logged()
    {
        using var context = new SensitiveIdentityConflictContext();
        context.Attach(
            new CompositeKey
            {
                Id1 = 77,
                Id2 = 78,
                AlternateId1 = 66,
                AlternateId2 = 67
            });

        Assert.Equal(
            CoreStrings.IdentityConflictSensitive("CompositeKey", "{Id1: 77, Id2: 78}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 77,
                    Id2 = 78,
                    AlternateId1 = 66,
                    AlternateId2 = 68
                })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_composite_alternate_key_values_logged()
    {
        using var context = new SensitiveIdentityConflictContext();
        context.Attach(
            new CompositeKey
            {
                Id1 = 77,
                Id2 = 78,
                AlternateId1 = 66,
                AlternateId2 = 67
            });

        Assert.Equal(
            CoreStrings.IdentityConflictSensitive("CompositeKey", "{AlternateId1: 66, AlternateId2: 67}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 77,
                    Id2 = 79,
                    AlternateId1 = 66,
                    AlternateId2 = 67
                })).Message);
    }

    [Fact]
    public void Identity_conflict_throws_for_owned_composite_primary_key_logged()
    {
        using var context = new SensitiveIdentityConflictContext();
        context.Attach(
            new CompositeKey
            {
                Id1 = 77,
                Id2 = 78,
                AlternateId1 = 66,
                AlternateId2 = 67,
                Owned = new CompositeKeyOwned()
            });

        var duplicateOwned = new CompositeKeyOwned();
        context.Entry(duplicateOwned).Property("CompositeKeyId1").CurrentValue = 77;
        context.Entry(duplicateOwned).Property("CompositeKeyId2").CurrentValue = 78;

        Assert.Equal(
            CoreStrings.IdentityConflictOwnedSensitive("CompositeKeyOwned", "{CompositeKeyId1: 77, CompositeKeyId2: 78}"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 177,
                    Id2 = 178,
                    AlternateId1 = 166,
                    AlternateId2 = 168,
                    Owned = duplicateOwned
                })).Message);
    }

    [Fact]
    public void Identity_null_throws_for_primary_key()
    {
        using var context = new IdentityConflictContext();
        Assert.Equal(
            CoreStrings.InvalidKeyValue("SingleKey", "Id"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = null, AlternateId = 67 })).Message);
    }

    [Fact]
    public void Identity_null_throws_for_alternate_key()
    {
        using var context = new IdentityConflictContext();
        Assert.Equal(
            CoreStrings.InvalidAlternateKeyValue("SingleKey", "AlternateId"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new SingleKey { Id = 77, AlternateId = null })).Message);
    }

    [Fact]
    public void Identity_null_throws_for_composite_primary_key()
    {
        using var context = new IdentityConflictContext();
        Assert.Equal(
            CoreStrings.InvalidKeyValue("CompositeKey", "Id2"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 77,
                    Id2 = null,
                    AlternateId1 = 66,
                    AlternateId2 = 68
                })).Message);
    }

    [Fact]
    public void Identity_null_throws_for_composite_alternate_key()
    {
        using var context = new IdentityConflictContext();
        Assert.Equal(
            CoreStrings.InvalidAlternateKeyValue("CompositeKey", "AlternateId2"),
            Assert.Throws<InvalidOperationException>(() => context.Attach(
                new CompositeKey
                {
                    Id1 = 77,
                    Id2 = 79,
                    AlternateId1 = 66,
                    AlternateId2 = null
                })).Message);
    }

    [Theory, InlineData(EntityState.Added), InlineData(EntityState.Unchanged), InlineData(EntityState.Modified),
     InlineData(EntityState.Deleted)]
    public void Failed_tracking_due_to_alternate_key_conflict_leaves_nothing_registered(EntityState state)
    {
        using var context = new FailedTrackingContext();
        var stateManager = GetStateManager(context);
        var primaryKey = context.Model.FindEntityType(typeof(FailedTrackingMultiKey))!.FindPrimaryKey()!;
        var existing = context.Attach(new FailedTrackingMultiKey { Id = 77, Code = 66, Zip = 55 }).Entity;

        // Keys are registered in the order Code, Id, Zip, so the primary key is registered before the conflict is found.
        var conflicting = new FailedTrackingMultiKey { Id = 78, Code = 67, Zip = 55 };
        Assert.Throws<InvalidOperationException>(() => context.Entry(conflicting).State = state);

        Assert.Same(existing, Assert.Single(context.ChangeTracker.Entries()).Entity);
        Assert.Null(stateManager.TryGetEntry(primaryKey, new object[] { 78 }));
        Assert.Equal(EntityState.Detached, context.Entry(conflicting).State);
        Assert.False(context.ChangeTracker.HasChanges());

        // None of the keys of the conflicting entity is reserved.
        context.Attach(new FailedTrackingMultiKey { Id = 78, Code = 67, Zip = 56 });
        Assert.Equal(2, context.ChangeTracker.Entries().Count());

        // And the context can still be used to save changes.
        Assert.Equal(0, context.SaveChanges());
    }

    [Fact]
    public void Failed_tracking_due_to_primary_key_conflict_leaves_nothing_registered()
    {
        using var context = new FailedTrackingContext();
        var existing = context.Attach(new FailedTrackingSingle { Id = 77, AlternateId = 66 }).Entity;

        var conflicting = new FailedTrackingSingle { Id = 77, AlternateId = 67 };
        Assert.Throws<InvalidOperationException>(() => context.Attach(conflicting));

        Assert.Same(existing, Assert.Single(context.ChangeTracker.Entries()).Entity);
        Assert.Equal(EntityState.Detached, context.Entry(conflicting).State);

        // The alternate key of the conflicting entity is not reserved.
        context.Attach(new FailedTrackingSingle { Id = 78, AlternateId = 67 });
        Assert.Equal(2, context.ChangeTracker.Entries().Count());
    }

    [Fact]
    public void Failed_tracking_due_to_composite_alternate_key_conflict_leaves_nothing_registered()
    {
        using var context = new FailedTrackingContext();
        var existing = context.Attach(new FailedTrackingComposite { Id1 = 1, Id2 = 1, Zip1 = 5, Zip2 = 6 }).Entity;

        var conflicting = new FailedTrackingComposite { Id1 = 1, Id2 = 2, Zip1 = 5, Zip2 = 6 };
        Assert.Throws<InvalidOperationException>(() => context.Add(conflicting));

        Assert.Same(existing, Assert.Single(context.ChangeTracker.Entries()).Entity);

        // Neither key of the conflicting entity is reserved.
        context.Attach(new FailedTrackingComposite { Id1 = 1, Id2 = 2, Zip1 = 5, Zip2 = 7 });
        Assert.Equal(2, context.ChangeTracker.Entries().Count());
    }

    [Fact]
    public void Entity_can_be_tracked_after_failed_tracking_once_the_conflict_is_resolved()
    {
        using var context = new FailedTrackingContext();
        var existing = context.Attach(new FailedTrackingSingle { Id = 77, AlternateId = 66 }).Entity;

        var conflicting = new FailedTrackingSingle { Id = 78, AlternateId = 66 };
        var entry = context.Entry(conflicting);
        Assert.Throws<InvalidOperationException>(() => context.Add(conflicting));

        context.Entry(existing).State = EntityState.Detached;
        context.Add(conflicting);

        // The same entry is used before and after the failure.
        Assert.Same(entry.GetInfrastructure(), context.Entry(conflicting).GetInfrastructure());
        Assert.Equal(EntityState.Added, entry.State);
        Assert.Same(conflicting, Assert.Single(context.ChangeTracker.Entries()).Entity);
    }

    [Fact]
    public void Failed_tracking_does_not_unregister_deleted_entry_sharing_the_primary_key()
    {
        using var context = new FailedTrackingContext();
        var stateManager = GetStateManager(context);
        var primaryKey = context.Model.FindEntityType(typeof(FailedTrackingMultiKey))!.FindPrimaryKey()!;

        var first = context.Attach(new FailedTrackingMultiKey { Id = 1, Code = 1, Zip = 1 }).Entity;
        context.Attach(new FailedTrackingMultiKey { Id = 3, Code = 3, Zip = 3 });
        context.Remove(first);
        var firstEntry = context.Entry(first).GetInfrastructure();

        // Keys are ordered Code, Id, Zip, so the primary key shares its identity with the deleted entry
        // before the Zip key conflict is found.
        Assert.Throws<InvalidOperationException>(
            () => context.Add(new FailedTrackingMultiKey { Id = 1, Code = 2, Zip = 3 }));

        Assert.Same(firstEntry, stateManager.TryGetEntry(primaryKey, new object[] { 1 }));
        Assert.Null(firstEntry.SharedIdentityEntry);
        Assert.Equal(EntityState.Deleted, firstEntry.EntityState);

        // The deleted entry can still be replaced by a new entry with the same primary key.
        var replacementEntry = context.Entry(
            context.Add(new FailedTrackingMultiKey { Id = 1, Code = 4, Zip = 4 }).Entity).GetInfrastructure();

        Assert.Same(firstEntry, replacementEntry.SharedIdentityEntry);
        Assert.Same(replacementEntry, firstEntry.SharedIdentityEntry);
        Assert.Same(replacementEntry, stateManager.TryGetEntry(primaryKey, new object[] { 1 }));
    }

    [Fact]
    public void Failed_tracking_raises_Tracking_but_not_Tracked_or_StateChanged()
    {
        using var context = new FailedTrackingContext();
        context.Attach(new FailedTrackingSingle { Id = 77, AlternateId = 66 });

        var tracking = 0;
        var tracked = 0;
        var stateChanged = 0;
        context.ChangeTracker.Tracking += (_, _) => tracking++;
        context.ChangeTracker.Tracked += (_, _) => tracked++;
        context.ChangeTracker.StateChanged += (_, _) => stateChanged++;

        Assert.Throws<InvalidOperationException>(
            () => context.Attach(new FailedTrackingSingle { Id = 78, AlternateId = 66 }));

        // Tracking is raised before the entity is registered, so it can't know that registration will fail.
        Assert.Equal(1, tracking);
        Assert.Equal(0, tracked);
        Assert.Equal(0, stateChanged);
    }

    [Fact]
    public void Failed_alternate_key_change_leaves_entry_registered_under_its_old_key()
    {
        using var context = new FailedTrackingContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var alternateKey = context.Model.FindEntityType(typeof(FailedTrackingSingle))!.GetKeys().Single(k => !k.IsPrimaryKey());

        var first = context.Add(new FailedTrackingSingle { Id = 1, AlternateId = 10 }).Entity;
        var second = context.Add(new FailedTrackingSingle { Id = 2, AlternateId = 20 }).Entity;
        var firstEntry = context.Entry(first).GetInfrastructure();
        var secondEntry = context.Entry(second).GetInfrastructure();

        second.AlternateId = 10;
        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());

        Assert.Same(firstEntry, stateManager.TryGetEntry(alternateKey, new object[] { 10 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(alternateKey, new object[] { 20 }));

        // The change is still pending, so it is still reported until the conflict is resolved.
        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());
        Assert.Same(secondEntry, stateManager.TryGetEntry(alternateKey, new object[] { 20 }));

        // Reverting the change leaves the entry registered.
        second.AlternateId = 20;
        context.ChangeTracker.DetectChanges();
        Assert.Same(firstEntry, stateManager.TryGetEntry(alternateKey, new object[] { 10 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(alternateKey, new object[] { 20 }));

        // Changing to a value that is not in use re-registers the entry.
        second.AlternateId = 30;
        context.ChangeTracker.DetectChanges();
        Assert.Null(stateManager.TryGetEntry(alternateKey, new object[] { 20 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(alternateKey, new object[] { 30 }));
    }

    [Fact]
    public void Failed_primary_key_change_leaves_entry_registered_under_its_old_key()
    {
        using var context = new FailedTrackingContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var primaryKey = context.Model.FindEntityType(typeof(FailedTrackingSingle))!.FindPrimaryKey()!;

        var first = context.Add(new FailedTrackingSingle { Id = 1, AlternateId = 10 }).Entity;
        var second = context.Add(new FailedTrackingSingle { Id = 2, AlternateId = 20 }).Entity;
        var firstEntry = context.Entry(first).GetInfrastructure();
        var secondEntry = context.Entry(second).GetInfrastructure();

        second.Id = 1;
        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());

        Assert.Same(firstEntry, stateManager.TryGetEntry(primaryKey, new object[] { 1 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(primaryKey, new object[] { 2 }));

        // Reverting the change leaves the entry registered.
        second.Id = 2;
        context.ChangeTracker.DetectChanges();
        Assert.Same(firstEntry, stateManager.TryGetEntry(primaryKey, new object[] { 1 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(primaryKey, new object[] { 2 }));

        // Changing to a value that is not in use re-registers the entry.
        second.Id = 3;
        context.ChangeTracker.DetectChanges();
        Assert.Null(stateManager.TryGetEntry(primaryKey, new object[] { 2 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(primaryKey, new object[] { 3 }));
    }

    [Fact]
    public void Failed_alternate_key_change_to_null_leaves_entry_registered_under_its_old_key()
    {
        using var context = new IdentityConflictContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var alternateKey = context.Model.FindEntityType(typeof(SingleKey))!.GetKeys().Single(k => !k.IsPrimaryKey());

        var entity = context.Add(new SingleKey { Id = 1, AlternateId = 10 }).Entity;
        var entry = context.Entry(entity).GetInfrastructure();

        entity.AlternateId = null;
        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());

        Assert.Same(entry, stateManager.TryGetEntry(alternateKey, new object[] { 10 }));

        entity.AlternateId = 10;
        context.ChangeTracker.DetectChanges();
        Assert.Same(entry, stateManager.TryGetEntry(alternateKey, new object[] { 10 }));
    }

    [Fact]
    public void Failed_primary_key_change_keeps_shared_identity_with_deleted_entry()
    {
        using var context = new FailedTrackingContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var primaryKey = context.Model.FindEntityType(typeof(FailedTrackingSingle))!.FindPrimaryKey()!;

        var deleted = context.Attach(new FailedTrackingSingle { Id = 1, AlternateId = 10 }).Entity;
        context.Attach(new FailedTrackingSingle { Id = 3, AlternateId = 30 });
        context.Remove(deleted);
        var deletedEntry = context.Entry(deleted).GetInfrastructure();

        var replacement = context.Add(new FailedTrackingSingle { Id = 1, AlternateId = 20 }).Entity;
        var replacementEntry = context.Entry(replacement).GetInfrastructure();
        Assert.Same(deletedEntry, replacementEntry.SharedIdentityEntry);

        replacement.Id = 3;
        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());

        Assert.Same(deletedEntry, replacementEntry.SharedIdentityEntry);
        Assert.Same(replacementEntry, deletedEntry.SharedIdentityEntry);
        Assert.Same(replacementEntry, stateManager.TryGetEntry(primaryKey, new object[] { 1 }));
    }

    [Fact]
    public void Entity_can_be_tracked_after_failed_tracking_once_its_key_is_changed()
    {
        using var context = new FailedTrackingContext();
        context.Attach(new FailedTrackingSingle { Id = 77, AlternateId = 66 });

        var conflicting = new FailedTrackingSingle { Id = 78, AlternateId = 66 };
        Assert.Throws<InvalidOperationException>(() => context.Add(conflicting));

        conflicting.AlternateId = 67;
        context.Add(conflicting);

        Assert.Equal(EntityState.Added, context.Entry(conflicting).State);
        Assert.Equal(2, context.ChangeTracker.Entries().Count());
    }

    [Fact]
    public void Failed_tracking_with_generated_key_and_alternate_key_conflict_can_be_retried()
    {
        using var context = new FailedTrackingContext();
        var existing = context.Add(new FailedTrackingGenerated { Code = 1 }).Entity;

        var conflicting = new FailedTrackingGenerated { Code = 1 };
        Assert.Throws<InvalidOperationException>(() => context.Add(conflicting));
        Assert.Same(existing, Assert.Single(context.ChangeTracker.Entries()).Entity);

        conflicting.Code = 2;
        context.Add(conflicting);

        Assert.Equal(EntityState.Added, context.Entry(conflicting).State);
        Assert.NotEqual(existing.Id, conflicting.Id);
        Assert.Equal(2, context.ChangeTracker.Entries().Count());
    }

    [Fact]
    public void Failed_graph_tracking_leaves_the_tracked_part_of_the_graph_consistent()
    {
        using var context = new FailedTrackingContext();
        var stateManager = GetStateManager(context);
        var childKey = context.Model.FindEntityType(typeof(FailedTrackingChild))!.FindPrimaryKey()!;

        var first = new FailedTrackingChild { Id = 1, Tag = 7 };
        var second = new FailedTrackingChild { Id = 2, Tag = 7 };
        var parent = new FailedTrackingParent { Id = 1, Children = { first, second } };

        Assert.Throws<InvalidOperationException>(() => context.Add(parent));

        // Entities attached before the failure stay tracked, the failing entity is not tracked.
        Assert.Equal(EntityState.Added, context.Entry(parent).State);
        Assert.Equal(EntityState.Added, context.Entry(first).State);
        Assert.Equal(EntityState.Detached, context.Entry(second).State);
        Assert.Equal(2, context.ChangeTracker.Entries().Count());
        Assert.Same(context.Entry(first).GetInfrastructure(), stateManager.TryGetEntry(childKey, new object[] { 1 }));
        Assert.Null(stateManager.TryGetEntry(childKey, new object[] { 2 }));
    }

    [Fact]
    public void Failed_key_change_of_property_in_two_keys_leaves_entry_registered_under_its_old_keys()
    {
        using var context = new FailedTrackingContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var entityType = context.Model.FindEntityType(typeof(FailedTrackingOverlappingKeys))!;
        var primaryKey = entityType.FindPrimaryKey()!;
        var alternateKey = entityType.GetKeys().Single(k => !k.IsPrimaryKey());

        var first = context.Add(new FailedTrackingOverlappingKeys { A = 1, B = 1, C = 1 }).Entity;
        var second = context.Add(new FailedTrackingOverlappingKeys { A = 2, B = 2, C = 1 }).Entity;
        var firstEntry = context.Entry(first).GetInfrastructure();
        var secondEntry = context.Entry(second).GetInfrastructure();

        // The primary key {A, B} can take the new value {1, 2}, but the alternate key {A, C} then conflicts.
        second.A = 1;
        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());

        Assert.Same(firstEntry, stateManager.TryGetEntry(primaryKey, new object[] { 1, 1 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(primaryKey, new object[] { 2, 2 }));
        Assert.Null(stateManager.TryGetEntry(primaryKey, new object[] { 1, 2 }));
        Assert.Same(firstEntry, stateManager.TryGetEntry(alternateKey, new object[] { 1, 1 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(alternateKey, new object[] { 2, 1 }));

        // Reverting the change leaves the entry registered, and the value {1, 2} is not reserved.
        second.A = 2;
        context.ChangeTracker.DetectChanges();
        Assert.Same(secondEntry, stateManager.TryGetEntry(primaryKey, new object[] { 2, 2 }));
        Assert.Same(secondEntry, stateManager.TryGetEntry(alternateKey, new object[] { 2, 1 }));

        context.Add(new FailedTrackingOverlappingKeys { A = 1, B = 2, C = 3 });
    }

    // Changing the primary key propagates the new value to the self-referencing foreign key, which is part of the alternate key,
    // so the alternate key is updated again in a nested call that must find it under the value in the relationship snapshot.
    [Fact]
    public void Key_change_propagated_to_self_referencing_foreign_key_in_alternate_key_leaves_no_stale_alternate_key()
    {
        using var context = new FailedTrackingContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var alternateKey = context.Model.FindEntityType(typeof(FailedTrackingSelfReference))!.GetKeys().Single(k => !k.IsPrimaryKey());

        // Added, since the keys of an entity that is already in the database can't be changed.
        var node = context.Add(new FailedTrackingSelfReference { Id = 1, ParentId = 1 }).Entity;
        var entry = context.Entry(node).GetInfrastructure();

        node.Id = 2;
        context.ChangeTracker.DetectChanges();

        Assert.Equal(2, node.ParentId);
        Assert.Same(entry, stateManager.TryGetEntry(alternateKey, new object[] { 2, 2 }));
        Assert.Null(stateManager.TryGetEntry(alternateKey, new object[] { 1, 1 }));
        Assert.Null(stateManager.TryGetEntry(alternateKey, new object[] { 2, 1 }));

        context.Entry(node).State = EntityState.Detached;

        Assert.Null(stateManager.TryGetEntry(alternateKey, new object[] { 2, 2 }));
        Assert.Same(
            context.Entry(context.Add(new FailedTrackingSelfReference { Id = 2, ParentId = 1 }).Entity).GetInfrastructure(),
            stateManager.TryGetEntry(alternateKey, new object[] { 2, 1 }));
    }

    // Marking a detached entry as Modified snapshots its original values, which must not outlive the failure.
    [Fact]
    public void Entity_can_be_tracked_after_failed_Update_once_its_key_is_changed()
    {
        using var context = new FailedTrackingContext();
        context.Attach(new FailedTrackingSingle { Id = 77, AlternateId = 66 });

        var conflicting = new FailedTrackingSingle { Id = 78, AlternateId = 66 };
        Assert.Throws<InvalidOperationException>(() => context.Update(conflicting));

        conflicting.AlternateId = 67;
        context.Attach(conflicting);

        Assert.Equal(EntityState.Unchanged, context.Entry(conflicting).State);
        Assert.False(context.ChangeTracker.HasChanges());
        Assert.Equal(0, context.SaveChanges());
    }

    // The alternate key is registered before the primary key conflict is found, which replaces the Deleted entry in its map.
    [Fact]
    public void Failed_tracking_restores_deleted_entry_replaced_in_alternate_key_map()
    {
        using var context = new FailedTrackingContext();
        var stateManager = GetStateManager(context);
        var alternateKey = context.Model.FindEntityType(typeof(FailedTrackingSingle))!.GetKeys().Single(k => !k.IsPrimaryKey());

        var deleted = context.Attach(new FailedTrackingSingle { Id = 77, AlternateId = 66 }).Entity;
        context.Attach(new FailedTrackingSingle { Id = 78, AlternateId = 65 });
        context.Remove(deleted);
        var deletedEntry = context.Entry(deleted).GetInfrastructure();

        Assert.Throws<InvalidOperationException>(() => context.Add(new FailedTrackingSingle { Id = 78, AlternateId = 66 }));

        Assert.Same(deletedEntry, stateManager.TryGetEntry(alternateKey, new object[] { 66 }));
        Assert.Equal(EntityState.Deleted, deletedEntry.EntityState);
    }

    // The keys are processed in the order Code, Id, Zip, so the Deleted entry is still linked to the new entry through the
    // primary key when its Code registration is restored. Tracking a shared-type entity changes how Deleted entries are found.
    [Fact]
    public void Failed_tracking_restores_deleted_entry_sharing_the_primary_key_in_alternate_key_map()
    {
        using var context = new FailedTrackingContext();
        var stateManager = GetStateManager(context);
        var entityType = context.Model.FindEntityType(typeof(FailedTrackingMultiKey))!;
        var primaryKey = entityType.FindPrimaryKey()!;
        var codeKey = entityType.GetKeys().Single(k => k.Properties.Single().Name == nameof(FailedTrackingMultiKey.Code));

        context.Set<Dictionary<string, object>>("FailedTrackingBag").Add(new Dictionary<string, object> { ["Id"] = 1 });
        var deleted = context.Attach(new FailedTrackingMultiKey { Id = 1, Code = 9, Zip = 7 }).Entity;
        context.Attach(new FailedTrackingMultiKey { Id = 2, Code = 5, Zip = 8 });
        context.Remove(deleted);
        var deletedEntry = context.Entry(deleted).GetInfrastructure();

        Assert.Throws<InvalidOperationException>(() => context.Add(new FailedTrackingMultiKey { Id = 1, Code = 9, Zip = 8 }));

        Assert.Same(deletedEntry, stateManager.TryGetEntry(codeKey, new object[] { 9 }));
        Assert.Same(deletedEntry, stateManager.TryGetEntry(primaryKey, new object[] { 1 }));
        Assert.Null(deletedEntry.SharedIdentityEntry);
    }

    // The new value of {Code, X} replaces a Deleted entry in its map before {Code, Y} conflicts.
    [Fact]
    public void Failed_key_change_of_property_in_two_keys_restores_deleted_entry_replaced_in_alternate_key_map()
    {
        using var context = new FailedTrackingContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var keyX = context.Model.FindEntityType(typeof(FailedTrackingTwoKeys))!.GetKeys()
            .Single(k => k.Properties.Any(p => p.Name == nameof(FailedTrackingTwoKeys.X)));

        var deleted = context.Attach(new FailedTrackingTwoKeys { Id = 3, Code = 2, X = 1, Y = 9 }).Entity;
        context.Remove(deleted);
        var deletedEntry = context.Entry(deleted).GetInfrastructure();
        var first = context.Add(new FailedTrackingTwoKeys { Id = 1, Code = 1, X = 1, Y = 1 }).Entity;
        context.Add(new FailedTrackingTwoKeys { Id = 2, Code = 2, X = 2, Y = 1 });
        var firstEntry = context.Entry(first).GetInfrastructure();

        first.Code = 2;
        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());

        Assert.Same(deletedEntry, stateManager.TryGetEntry(keyX, new object[] { 2, 1 }));
        Assert.Same(firstEntry, stateManager.TryGetEntry(keyX, new object[] { 1, 1 }));

        first.Code = 1;
        context.ChangeTracker.DetectChanges();

        Assert.Same(deletedEntry, stateManager.TryGetEntry(keyX, new object[] { 2, 1 }));
        Assert.Same(firstEntry, stateManager.TryGetEntry(keyX, new object[] { 1, 1 }));
    }

    // The alternate key on Code is processed before the primary key, so removing the Added entry from the alternate key map
    // must not use (or break) the shared identity with the Deleted entry.
    [Fact]
    public void Detaching_added_entry_sharing_identity_restores_deleted_entry_in_primary_key_map()
    {
        using var context = new FailedTrackingContext();
        var stateManager = GetStateManager(context);
        var entityType = context.Model.FindEntityType(typeof(FailedTrackingMultiKey))!;
        var codeKey = entityType.GetKeys().Single(k => k.Properties.Single().Name == nameof(FailedTrackingMultiKey.Code));

        var deleted = context.Attach(new FailedTrackingMultiKey { Id = 1, Code = 1, Zip = 1 }).Entity;
        context.Remove(deleted);
        var deletedEntry = context.Entry(deleted).GetInfrastructure();
        var added = context.Add(new FailedTrackingMultiKey { Id = 1, Code = 2, Zip = 2 }).Entity;

        context.Entry(added).State = EntityState.Detached;

        Assert.Same(deletedEntry, stateManager.TryGetEntry(entityType.FindPrimaryKey()!, new object[] { 1 }));
        Assert.Same(deletedEntry, stateManager.TryGetEntry(codeKey, new object[] { 1 }));
        Assert.Null(stateManager.TryGetEntry(codeKey, new object[] { 2 }));
        Assert.Null(deletedEntry.SharedIdentityEntry);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Detaching_deleted_entry_sharing_identity_leaves_nothing_registered_for_it(bool acceptAllChanges)
    {
        using var context = new FailedTrackingContext();
        var stateManager = GetStateManager(context);
        var entityType = context.Model.FindEntityType(typeof(FailedTrackingMultiKey))!;
        var codeKey = entityType.GetKeys().Single(k => k.Properties.Single().Name == nameof(FailedTrackingMultiKey.Code));

        var deleted = context.Attach(new FailedTrackingMultiKey { Id = 1, Code = 1, Zip = 1 }).Entity;
        context.Remove(deleted);
        var added = context.Add(new FailedTrackingMultiKey { Id = 1, Code = 2, Zip = 2 }).Entity;
        var addedEntry = context.Entry(added).GetInfrastructure();

        if (acceptAllChanges)
        {
            context.ChangeTracker.AcceptAllChanges();
        }
        else
        {
            context.Entry(deleted).State = EntityState.Detached;
        }

        Assert.Equal(EntityState.Detached, context.Entry(deleted).State);
        Assert.Same(addedEntry, stateManager.TryGetEntry(entityType.FindPrimaryKey()!, new object[] { 1 }));
        Assert.Same(addedEntry, stateManager.TryGetEntry(codeKey, new object[] { 2 }));
        Assert.Null(stateManager.TryGetEntry(codeKey, new object[] { 1 }));
        Assert.Null(addedEntry.SharedIdentityEntry);
    }

    // Changing an alternate key of the Added entry must not break its shared identity with the Deleted entry,
    // otherwise SaveChanges sends a delete and an insert for the same primary key.
    [Fact]
    public void Alternate_key_change_of_added_entry_sharing_identity_is_saved_as_update()
    {
        using var context = new FailedTrackingContext();
        context.Add(new FailedTrackingMultiKey { Id = 1, Code = 1, Zip = 1 });
        context.SaveChanges();

        context.Remove(context.Set<FailedTrackingMultiKey>().Single());
        var added = context.Add(new FailedTrackingMultiKey { Id = 1, Code = 1, Zip = 1 }).Entity;
        added.Code = 2;
        context.ChangeTracker.DetectChanges();
        context.SaveChanges();

        Assert.Equal(EntityState.Unchanged, Assert.Single(context.ChangeTracker.Entries()).State);

        context.ChangeTracker.Clear();
        Assert.Equal(2, context.Set<FailedTrackingMultiKey>().Single().Code);
    }

    // A failed key change leaves the entry registered under its old key value, which must go when the entry is detached.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Detaching_entity_after_failed_key_change_frees_its_old_key(bool primaryKey)
    {
        using var context = new FailedTrackingContext();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var stateManager = GetStateManager(context);
        var entityType = context.Model.FindEntityType(typeof(FailedTrackingSingle))!;
        var key = primaryKey ? entityType.FindPrimaryKey()! : entityType.GetKeys().Single(k => !k.IsPrimaryKey());

        var first = context.Add(new FailedTrackingSingle { Id = 1, AlternateId = 10 }).Entity;
        var second = context.Add(new FailedTrackingSingle { Id = 2, AlternateId = 20 }).Entity;
        var firstEntry = context.Entry(first).GetInfrastructure();

        if (primaryKey)
        {
            second.Id = 1;
        }
        else
        {
            second.AlternateId = 10;
        }

        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.DetectChanges());

        context.Entry(second).State = EntityState.Detached;

        Assert.Same(firstEntry, stateManager.TryGetEntry(key, primaryKey ? new object[] { 1 } : new object[] { 10 }));
        Assert.Null(stateManager.TryGetEntry(key, primaryKey ? new object[] { 2 } : new object[] { 20 }));

        context.Add(new FailedTrackingSingle { Id = 2, AlternateId = 20 });
        Assert.Equal(2, context.ChangeTracker.Entries().Count());
    }

    [Fact]
    public async Task Failed_AddAsync_due_to_alternate_key_conflict_leaves_nothing_registered()
    {
        using var context = new FailedTrackingContext();
        var first = new FailedTrackingSingle { Id = 1, AlternateId = 5 };
        context.Add(first);
        await context.SaveChangesAsync();

        var second = new FailedTrackingSingle { Id = 2, AlternateId = 5 };
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await context.AddAsync(second));

        Assert.Same(first, Assert.Single(context.ChangeTracker.Entries()).Entity);
        Assert.False(context.ChangeTracker.HasChanges());
        Assert.Equal(EntityState.Detached, context.Entry(second).State);

        // The primary key of the entity that failed to be tracked is not reserved.
        context.Attach(new FailedTrackingSingle { Id = 2, AlternateId = 6 });

        // Removing the original entity and saving doesn't insert the entity that failed to be tracked.
        context.Remove(first);
        await context.SaveChangesAsync();
        Assert.Equal(EntityState.Unchanged, context.Entry(context.ChangeTracker.Entries<FailedTrackingSingle>().Single().Entity).State);
    }

    private static IStateManager GetStateManager(DbContext context)
        => ((IInfrastructure<IServiceProvider>)context).Instance.GetRequiredService<IStateManager>();

    private class FailedTrackingContext : DbContext
    {
        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInMemoryDatabase(nameof(FailedTrackingContext) + Guid.NewGuid())
                .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider);

        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<FailedTrackingSingle>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasAlternateKey(e => e.AlternateId);
                b.Property(e => e.Id).ValueGeneratedNever();
            });

            modelBuilder.Entity<FailedTrackingComposite>(b =>
            {
                b.HasKey(e => new { e.Id1, e.Id2 });
                b.HasAlternateKey(e => new { e.Zip1, e.Zip2 });
            });

            modelBuilder.Entity<FailedTrackingMultiKey>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasAlternateKey(e => e.Code);
                b.HasAlternateKey(e => e.Zip);
                b.Property(e => e.Id).ValueGeneratedNever();
            });

            modelBuilder.Entity<FailedTrackingGenerated>(b => b.HasAlternateKey(e => e.Code));

            modelBuilder.Entity<FailedTrackingParent>(b => b.Property(e => e.Id).ValueGeneratedNever());
            modelBuilder.Entity<FailedTrackingChild>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.HasAlternateKey(e => e.Tag);
                });

            modelBuilder.Entity<FailedTrackingOverlappingKeys>(b =>
            {
                b.HasKey(e => new { e.A, e.B });
                b.HasAlternateKey(e => new { e.A, e.C });
            });

            modelBuilder.Entity<FailedTrackingTwoKeys>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasAlternateKey(e => new { e.Code, e.X });
                b.HasAlternateKey(e => new { e.Code, e.Y });
            });

            modelBuilder.Entity<FailedTrackingSelfReference>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.HasAlternateKey(e => new { e.Id, e.ParentId });
                b.HasOne<FailedTrackingSelfReference>().WithMany().HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.SharedTypeEntity<Dictionary<string, object>>(
                "FailedTrackingBag", b => b.IndexerProperty<int>("Id").ValueGeneratedNever());
        }
    }

    private class FailedTrackingSingle
    {
        public int Id { get; set; }
        public int AlternateId { get; set; }
    }

    private class FailedTrackingComposite
    {
        public int Id1 { get; set; }
        public int Id2 { get; set; }
        public int Zip1 { get; set; }
        public int Zip2 { get; set; }
    }

    private class FailedTrackingMultiKey
    {
        public int Id { get; set; }
        public int Code { get; set; }
        public int Zip { get; set; }
    }

    private class FailedTrackingGenerated
    {
        public int Id { get; set; }
        public int Code { get; set; }
    }

    private class FailedTrackingParent
    {
        public int Id { get; set; }
        public List<FailedTrackingChild> Children { get; } = [];
    }

    private class FailedTrackingChild
    {
        public int Id { get; set; }
        public int Tag { get; set; }
        public int? ParentId { get; set; }
        public FailedTrackingParent? Parent { get; set; }
    }

    private class FailedTrackingOverlappingKeys
    {
        public int A { get; set; }
        public int B { get; set; }
        public int C { get; set; }
    }

    private class FailedTrackingTwoKeys
    {
        public int Id { get; set; }
        public int Code { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    private class FailedTrackingSelfReference
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
    }

    private class SensitiveIdentityConflictContext : IdentityConflictContext
    {
        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInMemoryDatabase(nameof(IdentityConflictContext))
                .EnableSensitiveDataLogging()
                .UseInternalServiceProvider(InMemoryFixture.DefaultSensitiveServiceProvider);
    }

    private class IdentityConflictContext(params IInterceptor[] interceptors) : DbContext
    {
        private readonly IInterceptor[] _interceptors = interceptors;

        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .AddInterceptors(_interceptors)
                .UseInMemoryDatabase(nameof(IdentityConflictContext))
                .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider);

        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SingleKey>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasAlternateKey(e => e.AlternateId);
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Property(e => e.AlternateId).ValueGeneratedNever();
                b.OwnsOne(e => e.Owned);
            });

            modelBuilder.Entity<CompositeKey>(b =>
            {
                b.HasKey(e => new { e.Id1, e.Id2 });
                b.HasAlternateKey(e => new { e.AlternateId1, e.AlternateId2 });
                b.OwnsOne(e => e.Owned);
            });
        }
    }

    private class SingleKeyOwned
    {
        public string Value { get; set; } = null!;
    }

    private class CompositeKeyOwned
    {
        public string Value { get; set; } = null!;
    }

    private class SingleKey
    {
        public int? Id { get; set; }
        public int? AlternateId { get; set; }

        public string Value { get; set; } = null!;

        public SingleKeyOwned Owned { get; set; } = null!;
    }

    private class CompositeKey
    {
        public int? Id1 { get; set; }
        public int? Id2 { get; set; }

        public int? AlternateId1 { get; set; }
        public int? AlternateId2 { get; set; }

        public string Value { get; set; } = null!;

        public CompositeKeyOwned Owned { get; set; } = null!;
    }

    private class WidgetContext : DbContext
    {
        public DbSet<Widget> Widgets { get; set; } = null!;

        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInMemoryDatabase(nameof(WidgetContext) + Guid.NewGuid())
                .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider);
    }

    [Fact]
    public void StartTracking_is_no_op_if_entity_is_already_tracked()
    {
        var model = BuildModel();
        var categoryType = model.FindEntityType(typeof(Category));
        var stateManager = CreateStateManager(model);

        var category = new Category { Id = 77, PrincipalId = 777 };
        var snapshot = new Snapshot<int, string, int>(77, "Bjork", 777);

        var entry = stateManager.StartTrackingFromQuery(categoryType!, category, snapshot);

        Assert.Same(entry, stateManager.StartTrackingFromQuery(categoryType!, category, snapshot));
    }

    [Fact]
    public void StartTracking_throws_for_invalid_entity_key()
    {
        var model = BuildModel();
        var stateManager = CreateStateManager(model);

        var entry = stateManager.GetOrCreateEntry(
            new Dogegory { Id = null! });

        Assert.Equal(
            CoreStrings.InvalidKeyValue("Dogegory", "Id"),
            Assert.Throws<InvalidOperationException>(() => stateManager.StartTracking(entry)).Message);
    }

    [Fact]
    public void StartTracking_throws_for_invalid_alternate_key()
    {
        var model = BuildModel();
        var stateManager = CreateStateManager(model);

        var entry = stateManager.GetOrCreateEntry(
            new Category { Id = 77, PrincipalId = null });

        Assert.Equal(
            CoreStrings.InvalidAlternateKeyValue("Category", "PrincipalId"),
            Assert.Throws<InvalidOperationException>(() => stateManager.StartTracking(entry)).Message);
    }

    [Fact]
    public void Can_get_existing_entry_even_if_state_not_yet_set()
    {
        var stateManager = CreateStateManager(BuildModel());
        var category = new Category { Id = 1 };

        var entry = stateManager.GetOrCreateEntry(category);
        var entry2 = stateManager.GetOrCreateEntry(category);

        Assert.Same(entry, entry2);
        Assert.Equal(EntityState.Detached, entry.EntityState);
    }

    [Fact]
    public void Can_stop_tracking_and_then_start_tracking_again()
    {
        var stateManager = CreateStateManager(BuildModel());
        var category = new Category { Id = 1, PrincipalId = 777 };

        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);
        entry.SetEntityState(EntityState.Detached);
        entry.SetEntityState(EntityState.Added);

        var entry2 = stateManager.GetOrCreateEntry(category);
        Assert.Same(entry, entry2);
    }

    [Fact]
    public void Can_stop_tracking_and_then_start_tracking_using_a_new_state_entry()
    {
        var stateManager = CreateStateManager(BuildModel());
        var category = new Category { Id = 1, PrincipalId = 777 };

        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);
        entry.SetEntityState(EntityState.Detached);

        var entry2 = stateManager.GetOrCreateEntry(category);
        Assert.NotSame(entry, entry2);

        entry2.SetEntityState(EntityState.Added);
    }

    [Fact]
    public void StopTracking_releases_reference_to_entry()
    {
        var stateManager = CreateStateManager(BuildModel());
        var category = new Category { Id = 1, PrincipalId = 777 };

        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);
        entry.SetEntityState(EntityState.Detached);

        var entry2 = stateManager.GetOrCreateEntry(category);
        entry2.SetEntityState(EntityState.Added);

        Assert.NotSame(entry, entry2);
        Assert.Equal(EntityState.Detached, entry.EntityState);
    }

    [Fact]
    public void StopTracking_filters_recorded_referrers_across_keys_without_mutating_previous_results()
    {
        var stateManager = CreateStateManager(BuildModel());
        var entries = Enumerable.Range(1, 3)
            .Select(id => stateManager.GetOrCreateEntry(new Widget { Id = id, ChildWidgets = [] }))
            .ToArray();
        foreach (var trackedEntry in entries)
        {
            trackedEntry.SetEntityState(EntityState.Added);
        }

        var entry = entries[0];
        var parent = entry.EntityType.FindNavigation(nameof(Widget.ParentWidget))!;
        var children = entry.EntityType.FindNavigation(nameof(Widget.ChildWidgets))!;
        var singleMatch = new Widget { Id = 101 };
        var allMatch = new Widget { Id = 102 };
        var mixed = new Widget { Id = 103 };
        var singleNonmatch = new Widget { Id = 104 };
        var allNonmatch = new Widget { Id = 105 };
        stateManager.RecordReferencedUntrackedEntity(singleMatch, parent, entry);
        stateManager.RecordReferencedUntrackedEntity(allMatch, parent, entry);
        stateManager.RecordReferencedUntrackedEntity(allMatch, children, entry);
        stateManager.RecordReferencedUntrackedEntity(mixed, parent, entry);
        stateManager.RecordReferencedUntrackedEntity(mixed, children, entries[2]);
        stateManager.RecordReferencedUntrackedEntity(mixed, children, entry);
        stateManager.RecordReferencedUntrackedEntity(mixed, parent, entries[1]);
        stateManager.RecordReferencedUntrackedEntity(mixed, parent, entry);
        stateManager.RecordReferencedUntrackedEntity(singleNonmatch, children, entries[1]);
        stateManager.RecordReferencedUntrackedEntity(allNonmatch, parent, entries[2]);
        stateManager.RecordReferencedUntrackedEntity(allNonmatch, children, entries[1]);
        var previousReferrers = stateManager.GetRecordedReferrers(mixed, clear: false);
        var expectedPrevious = previousReferrers.ToArray();
        using var enumerator = previousReferrers.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Same(entry, enumerator.Current.Item2);

        entry.SetEntityState(EntityState.Detached);

        Assert.Equal(EntityState.Detached, entry.EntityState);
        Assert.All(entries.Skip(1), survivor => Assert.Equal(EntityState.Added, survivor.EntityState));
        Assert.Empty(stateManager.GetRecordedReferrers(singleMatch, clear: false));
        Assert.Empty(stateManager.GetRecordedReferrers(allMatch, clear: false));
        Assert.Equal(
            [
                Tuple.Create<INavigationBase, InternalEntityEntry>(children, entries[2]),
                Tuple.Create<INavigationBase, InternalEntityEntry>(parent, entries[1])
            ],
            stateManager.GetRecordedReferrers(mixed, clear: false));
        Assert.Equal(
            [Tuple.Create<INavigationBase, InternalEntityEntry>(children, entries[1])],
            stateManager.GetRecordedReferrers(singleNonmatch, clear: false));
        Assert.Equal(
            [
                Tuple.Create<INavigationBase, InternalEntityEntry>(parent, entries[2]),
                Tuple.Create<INavigationBase, InternalEntityEntry>(children, entries[1])
            ],
            stateManager.GetRecordedReferrers(allNonmatch, clear: false));
        Assert.Equal(expectedPrevious, previousReferrers);
        foreach (var expected in expectedPrevious.Skip(1))
        {
            Assert.True(enumerator.MoveNext());
            Assert.Same(expected, enumerator.Current);
        }

        Assert.False(enumerator.MoveNext());
        Assert.Equal(
            [
                Tuple.Create<INavigationBase, InternalEntityEntry>(children, entries[2]),
                Tuple.Create<INavigationBase, InternalEntityEntry>(parent, entries[1])
            ],
            stateManager.GetRecordedReferrers(mixed, clear: true));
        Assert.Empty(stateManager.GetRecordedReferrers(mixed, clear: false));
    }

    [Fact]
    public void Entry_for_untracked_entity_is_cached_while_the_entity_is_referenced()
    {
        var stateManager = CreateStateManager(BuildModel());
        var category = new Category { Id = 1, PrincipalId = 777 };

        // GetOrCreateEntry (e.g. via ctx.Entry(category)) caches an entry for the untracked entity so
        // that the same entry is returned and a subsequent Add/Attach acts on it. This must keep working
        // as long as the entity is referenced.
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Detached);

        Assert.Same(entry, stateManager.TryGetEntry(category));
    }

    [Fact]
    public void Entry_for_untracked_entity_does_not_keep_the_entity_alive()
    {
        var stateManager = CreateStateManager(BuildModel());

        // The detached-entity cache must not prevent the entity from being collected once nothing else
        // references it, even while the state manager (context) is still alive (issue #33557).
        var reference = CreateDetachedEntry(stateManager);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(reference.IsAlive);

        // Keep the state manager (which owns the detached-entity cache) alive across the collection;
        // otherwise the cache could be collected along with it and the entity would be released even
        // with a strong cache, making this test pass without actually exercising the weak reference.
        GC.KeepAlive(stateManager);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateDetachedEntry(IStateManager stateManager)
    {
        var category = new Category { Id = 1, PrincipalId = 777 };
        stateManager.GetOrCreateEntry(category).SetEntityState(EntityState.Detached);
        return new WeakReference(category);
    }

    [Fact]
    public void Entry_for_untracked_entity_survives_collection_while_the_entity_is_referenced()
    {
        var stateManager = CreateStateManager(BuildModel());
        var category = new Category { Id = 1, PrincipalId = 777 };

        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Detached);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        // While the entity is still referenced, the weak cache must not drop the entry: the same entry
        // must be returned so a subsequent Add/Attach acts on it (entry-stability contract, issue #33557).
        Assert.Same(entry, stateManager.TryGetEntry(category));
    }

    [Fact]
    public void Entry_for_untracked_shared_type_entity_does_not_keep_the_entity_alive()
    {
        var model = BuildModelWithSharedType();
        var stateManager = CreateStateManager(model);
        var entityType = model.FindEntityType("SharedCategoryA")!;

        // Shared-type entities are cached in a per-type sub-map; that sub-map's detached cache must also
        // hold entries weakly so the entity can be collected once nothing else references it (issue #33557).
        var reference = CreateDetachedSharedTypeEntry(stateManager, entityType);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(reference.IsAlive);

        GC.KeepAlive(stateManager);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateDetachedSharedTypeEntry(IStateManager stateManager, IEntityType entityType)
    {
        var entity = new Category { Id = 1, PrincipalId = 777 };
        stateManager.GetOrCreateEntry(entity, entityType).SetEntityState(EntityState.Detached);
        return new WeakReference(entity);
    }

    [Fact]
    public void Detaching_a_tracked_graph_does_not_retain_references_to_detached_entities()
    {
        using var context = new WidgetContext();

        // Reproduces the issue's pattern: add a graph, then detach it by iterating and setting each
        // entity to Detached (detaching the principal cascade-detaches the dependents, so the later
        // iterations call ctx.Entry(...) on already-detached entities, caching detached entries).
        // The context must not retain references to those entities once they are no longer referenced.
        var references = AddAndDetachGraph(context);

        Assert.Empty(context.ChangeTracker.Entries());

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.All(references, reference => Assert.False(reference.IsAlive));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] AddAndDetachGraph(WidgetContext context)
    {
        var root = new Widget { Id = -1 };
        var child = new Widget { Id = -2, ParentWidget = root };
        var grandChild = new Widget { Id = -3, ParentWidget = child };
        root.ChildWidgets = [child];
        child.ChildWidgets = [grandChild];

        context.Add(grandChild);

        foreach (var entity in new object[] { root, child, grandChild })
        {
            context.Entry(entity).State = EntityState.Detached;
        }

        return [new WeakReference(root), new WeakReference(child), new WeakReference(grandChild)];
    }

    [Fact]
    public void Can_add_an_equivalent_graph_after_detaching_a_graph_with_the_same_keys()
    {
        using var context = new WidgetContext();

        var first = BuildWidgetGraph();

        // Capture the first graph's instances up front: detaching cascades through the graph and
        // nulls the navigations, so they can't be reached from 'first' afterwards.
        var firstGraph = new object[] { first, first.ParentWidget!, first.ParentWidget!.ParentWidget! };

        context.Add(first);
        foreach (var entity in firstGraph)
        {
            context.Entry(entity).State = EntityState.Detached;
        }

        var second = BuildWidgetGraph();

        // Must not throw an identity conflict and must not pull the detached first graph back in.
        context.Add(second);

        var entries = context.ChangeTracker.Entries().ToList();
        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.Equal(EntityState.Added, e.State));
        Assert.DoesNotContain(entries, e => firstGraph.Contains(e.Entity));

        context.SaveChanges();

        Assert.Equal(3, context.Set<Widget>().Count());

        // Builds a three-level chain (root -> child -> grandChild) with the same keys each time, and
        // returns the leaf so adding it pulls in the whole graph via its to-principal navigations.
        static Widget BuildWidgetGraph()
        {
            var root = new Widget { Id = -1 };
            var child = new Widget { Id = -2, ParentWidget = root };
            var grandChild = new Widget { Id = -3, ParentWidget = child };
            root.ChildWidgets = [child];
            child.ChildWidgets = [grandChild];
            return grandChild;
        }
    }

    [Fact]
    public void Throws_on_attempt_to_start_tracking_entity_with_null_key()
    {
        var stateManager = CreateStateManager(BuildModel());
        var entity = new Dogegory();

        var entry = stateManager.GetOrCreateEntry(entity);

        Assert.Equal(
            CoreStrings.InvalidKeyValue("Dogegory", "Id"),
            Assert.Throws<InvalidOperationException>(() => stateManager.StartTracking(entry)).Message);
    }

    [Fact]
    public void Throws_on_attempt_to_start_tracking_with_wrong_manager()
    {
        var model = BuildModel();
        var stateManager = CreateStateManager(model);
        var stateManager2 = CreateStateManager(model);

        var entry = stateManager.GetOrCreateEntry(new Category());

        Assert.Equal(
            CoreStrings.WrongStateManager(nameof(Category)),
            Assert.Throws<InvalidOperationException>(() => stateManager2.StartTracking(entry)).Message);
    }

    [Fact]
    public void Will_get_new_entry_if_another_entity_with_the_same_key_is_already_tracked()
    {
        var stateManager = CreateStateManager(BuildModel());

        Assert.NotSame(
            stateManager.GetOrCreateEntry(
                new Category { Id = 77 }),
            stateManager.GetOrCreateEntry(
                new Category { Id = 77 }));
    }

    [Fact]
    public void Can_get_all_entities()
    {
        var stateManager = CreateStateManager(BuildModel());

        var productId1 = new Guid("984ade3c-2f7b-4651-a351-642e92ab7146");
        var productId2 = new Guid("0edc9136-7eed-463b-9b97-bdb9648ab877");

        stateManager.StartTracking(
                stateManager.GetOrCreateEntry(
                    new Category { Id = 77, PrincipalId = 777 }))
            .SetEntityState(EntityState.Unchanged);

        stateManager.StartTracking(
                stateManager.GetOrCreateEntry(
                    new Category { Id = 78, PrincipalId = 778 }))
            .SetEntityState(EntityState.Unchanged);

        stateManager.StartTracking(
                stateManager.GetOrCreateEntry(
                    new Product { Id = productId1 }))
            .SetEntityState(EntityState.Unchanged);

        stateManager.StartTracking(
                stateManager.GetOrCreateEntry(
                    new Product { Id = productId2 }))
            .SetEntityState(EntityState.Unchanged);

        Assert.Equal(4, stateManager.Entries.Count());

        Assert.Equal(
            new[] { 77, 78 },
            stateManager.Entries
                .Select(e => e.Entity)
                .OfType<Category>()
                .Select(e => e.Id)
                .OrderBy(k => k)
                .ToArray());

        Assert.Equal(
            new[] { productId2, productId1 },
            stateManager.Entries
                .Select(e => e.Entity)
                .OfType<Product>()
                .Select(e => e.Id)
                .OrderBy(k => k)
                .ToArray());
    }

    private class TestListener : INavigationFixer
    {
        public int ChangingCount;
        public int ChangedCount;
        public EntityState ChangingState;
        public EntityState ChangedState;

        public bool BeginDelayedFixup()
            => false;

        public void CompleteDelayedFixup()
        {
        }

        public void AbortDelayedFixup()
        {
        }

        public void NavigationReferenceChanged(
            InternalEntityEntry entry,
            INavigationBase navigationBase,
            object? oldValue,
            object? newValue)
        {
        }

        public void NavigationCollectionChanged(
            InternalEntityEntry entry,
            INavigationBase navigationBase,
            IEnumerable<object> added,
            IEnumerable<object> removed)
        {
        }

        public void TrackedFromQuery(InternalEntityEntry entry)
        {
        }

        public void KeyPropertyChanged(
            InternalEntityEntry entry,
            IProperty property,
            IEnumerable<IKey> containingPrincipalKeys,
            IEnumerable<IForeignKey> containingForeignKeys,
            object? oldValue,
            object? newValue)
        {
        }

        public void StateChanging(InternalEntityEntry entry, EntityState newState)
        {
            ChangingCount++;
            ChangingState = newState;
        }

        public void StateChanged(InternalEntityEntry entry, EntityState oldState, bool fromQuery)
        {
            ChangedCount++;
            ChangedState = oldState;

            Assert.False(fromQuery);
        }

        public void FixupResolved(InternalEntityEntry entry, InternalEntityEntry duplicateEntry)
        {
        }
    }

    [Fact]
    public void DetectChanges_is_called_for_all_tracked_entities_and_returns_true_if_any_changes_detected()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var entry1 = stateManager.GetOrCreateEntry(
            new Category
            {
                Id = 77,
                Name = "Beverages",
                PrincipalId = 777
            });
        var entry2 = stateManager.GetOrCreateEntry(
            new Category
            {
                Id = 78,
                Name = "Foods",
                PrincipalId = 778
            });
        var entry3 = stateManager.GetOrCreateEntry(
            new Category
            {
                Id = 79,
                Name = "Stuff",
                PrincipalId = 779
            });

        entry1.SetEntityState(EntityState.Unchanged);
        entry2.SetEntityState(EntityState.Unchanged);
        entry3.SetEntityState(EntityState.Unchanged);

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        ((Category)entry1.Entity).Name = "Egarevebs";
        ((Category)entry2.Entity).Name = "Doofs";
        ((Category)entry3.Entity).Name = "Ffuts";

        changeDetector.DetectChanges(stateManager);

        Assert.Equal(EntityState.Modified, entry1.EntityState);
        Assert.Equal(EntityState.Modified, entry2.EntityState);
        Assert.Equal(EntityState.Modified, entry3.EntityState);
    }

    [Fact]
    public void AcceptAllChanges_processes_all_tracked_entities()
    {
        var stateManager = CreateStateManager(BuildModel());

        var productId1 = new Guid("984ade3c-2f7b-4651-a351-642e92ab7146");
        var productId2 = new Guid("0edc9136-7eed-463b-9b97-bdb9648ab877");

        var entry1 = stateManager.GetOrCreateEntry(
            new Category { Id = 77, PrincipalId = 777 });
        var entry2 = stateManager.GetOrCreateEntry(
            new Category { Id = 78, PrincipalId = 778 });
        var entry3 = stateManager.GetOrCreateEntry(
            new Product { Id = productId1 });
        var entry4 = stateManager.GetOrCreateEntry(
            new Product { Id = productId2 });

        entry1.SetEntityState(EntityState.Added);
        entry2.SetEntityState(EntityState.Modified);
        entry3.SetEntityState(EntityState.Unchanged);
        entry4.SetEntityState(EntityState.Deleted);

        stateManager.AcceptAllChanges();

        Assert.Equal(3, stateManager.Entries.Count());
        Assert.Contains(entry1, stateManager.Entries);
        Assert.Contains(entry2, stateManager.Entries);
        Assert.Contains(entry3, stateManager.Entries);

        Assert.Equal(EntityState.Unchanged, entry1.EntityState);
        Assert.Equal(EntityState.Unchanged, entry2.EntityState);
        Assert.Equal(EntityState.Unchanged, entry3.EntityState);
        Assert.Equal(EntityState.Detached, entry4.EntityState);
    }

    [Fact]
    public void Can_get_all_dependent_entries()
    {
        var model = BuildModel();
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(model);
        model = contextServices.GetRequiredService<IModel>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var categoryEntry1 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Category { Id = 1, PrincipalId = 77 }));
        var categoryEntry2 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Category { Id = 2, PrincipalId = 78 }));
        var categoryEntry3 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Category { Id = 3, PrincipalId = 79 }));
        var categoryEntry4 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Category { Id = 4, PrincipalId = 0 }));
        var productEntry1 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Product { Id = Guid.NewGuid(), DependentId = 77 }));
        var productEntry2 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Product { Id = Guid.NewGuid(), DependentId = 77 }));
        var productEntry3 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Product { Id = Guid.NewGuid(), DependentId = 78 }));
        var productEntry4 = stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Product { Id = Guid.NewGuid(), DependentId = 78 }));
        stateManager.StartTracking(
            stateManager.GetOrCreateEntry(
                new Product { Id = Guid.NewGuid(), DependentId = null }));

        var fk = model.FindEntityType(typeof(Product))!.GetForeignKeys().Single();

        Assert.Equal(
            [productEntry1, productEntry2],
            stateManager.GetDependents(categoryEntry1, fk).ToArray());

        Assert.Equal(
            [productEntry3, productEntry4],
            stateManager.GetDependents(categoryEntry2, fk).ToArray());

        Assert.Empty(stateManager.GetDependents(categoryEntry3, fk).ToArray());
        Assert.Empty(stateManager.GetDependents(categoryEntry4, fk).ToArray());
    }

    [Fact]
    public void Does_not_throws_when_instance_of_unmapped_derived_type_is_used()
    {
        var model = BuildModel();
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(model);
        model = contextServices.GetRequiredService<IModel>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var entry = stateManager.GetOrCreateEntry(new SpecialProduct());

        Assert.Same(model.FindEntityType(typeof(Product)), entry.EntityType);
    }

    private static IStateManager CreateStateManager(IModel model)
        => InMemoryTestHelpers.Instance.CreateContextServices(model).GetRequiredService<IStateManager>();

    [Fact]
    public void CreateEntry_distinguishes_complex_properties_that_share_a_complex_type()
    {
        var model = BuildModelWithDuplicateComplexType();
        var stateManager = CreateStateManager(model);
        var entityType = model.FindEntityType(typeof(Place))!;

        var id = entityType.FindProperty(nameof(Place.Id))!;
        var note = entityType.FindProperty("Note")!;
        var origin = entityType.FindComplexProperty(nameof(Place.Origin))!;
        var destination = entityType.FindComplexProperty(nameof(Place.Destination))!;
        var originLatitude = origin.ComplexType.FindProperty(nameof(Coordinate.Latitude))!;
        var originLongitude = origin.ComplexType.FindProperty(nameof(Coordinate.Longitude))!;
        var destinationLatitude = destination.ComplexType.FindProperty(nameof(Coordinate.Latitude))!;
        var destinationLongitude = destination.ComplexType.FindProperty(nameof(Coordinate.Longitude))!;

        var entry = stateManager.CreateEntry(
            new Dictionary<IProperty, object?>
            {
                { id, 1 },
                { note, "Somewhere" },
                { originLatitude, 11 },
                { originLongitude, 12 },
                { destinationLatitude, 21 },
                { destinationLongitude, 22 }
            },
            entityType);

        Assert.Equal("Somewhere", entry[note]);
        Assert.Equal(11, entry[originLatitude]);
        Assert.Equal(12, entry[originLongitude]);
        Assert.Equal(21, entry[destinationLatitude]);
        Assert.Equal(22, entry[destinationLongitude]);

        var place = (Place)entry.Entity;
        Assert.Equal(11, place.Origin.Latitude);
        Assert.Equal(12, place.Origin.Longitude);
        Assert.Equal(21, place.Destination.Latitude);
        Assert.Equal(22, place.Destination.Longitude);
    }

    [Fact]
    public void CreateEntry_uses_sentinel_for_unsupplied_value_type_properties()
    {
        var model = BuildModelWithDuplicateComplexType();
        var stateManager = CreateStateManager(model);
        var entityType = model.FindEntityType(typeof(Place))!;

        var id = entityType.FindProperty(nameof(Place.Id))!;
        var origin = entityType.FindComplexProperty(nameof(Place.Origin))!;
        var originLatitude = origin.ComplexType.FindProperty(nameof(Coordinate.Latitude))!;
        var originLongitude = origin.ComplexType.FindProperty(nameof(Coordinate.Longitude))!;

        // Supply only the key and one coordinate component. The unsupplied non-nullable value-type
        // properties must fall back to their sentinel (default) values rather than null, which would
        // otherwise cause an invalid cast during materialization.
        var entry = stateManager.CreateEntry(
            new Dictionary<IProperty, object?> { { id, 1 }, { originLatitude, 11 } },
            entityType);

        Assert.Equal(1, entry[id]);
        Assert.Equal(11, entry[originLatitude]);
        Assert.Equal(originLongitude.Sentinel, entry[originLongitude]);

        var place = (Place)entry.Entity;
        Assert.Equal(11, place.Origin.Latitude);
        Assert.Equal(0, place.Origin.Longitude);
        Assert.Equal(0, place.Destination.Latitude);
        Assert.Equal(0, place.Destination.Longitude);
    }

    [Fact]
    public void CreateEntry_throws_for_property_from_another_entity_type()
    {
        var model = BuildModelWithDuplicateComplexType();
        var stateManager = CreateStateManager(model);
        var entityType = model.FindEntityType(typeof(Place))!;
        var otherEntityType = model.FindEntityType(typeof(Location))!;

        var id = entityType.FindProperty(nameof(Place.Id))!;
        var foreignProperty = otherEntityType.FindProperty(nameof(Location.Planet))!;

        Assert.Equal(
            CoreStrings.PropertyDoesNotBelong(
                foreignProperty.Name, otherEntityType.DisplayName(), entityType.DisplayName()),
            Assert.Throws<InvalidOperationException>(() => stateManager.CreateEntry(
                new Dictionary<IProperty, object?> { { id, 1 }, { foreignProperty, "Mars" } },
                entityType)).Message);
    }

    [Fact]
    public void CreateEntry_throws_for_complex_property_from_another_entity_type()
    {
        var model = BuildModelWithDuplicateComplexType();
        var stateManager = CreateStateManager(model);
        var entityType = model.FindEntityType(typeof(Place))!;
        var otherEntityType = model.FindEntityType(typeof(Pin))!;

        var id = entityType.FindProperty(nameof(Place.Id))!;
        var otherCoordinate = otherEntityType.FindComplexProperty(nameof(Pin.At))!;
        var foreignLatitude = otherCoordinate.ComplexType.FindProperty(nameof(Coordinate.Latitude))!;

        Assert.Equal(
            CoreStrings.PropertyDoesNotBelong(
                foreignLatitude.Name, otherEntityType.DisplayName(), entityType.DisplayName()),
            Assert.Throws<InvalidOperationException>(() => stateManager.CreateEntry(
                new Dictionary<IProperty, object?> { { id, 1 }, { foreignLatitude, 11 } },
                entityType)).Message);
    }

    public class Widget
    {
        public int Id { get; set; }

        public int? ParentWidgetId { get; set; }
        public Widget ParentWidget { get; set; } = null!;

        public List<Widget> ChildWidgets { get; set; } = null!;
    }

    private class Category
    {
        public int Id { get; set; }
        public int? PrincipalId { get; set; }
        public string Name { get; set; } = null!;
    }

    private class Product
    {
        public Guid Id { get; set; }
        public int? DependentId { get; set; }
        public string Name { get; set; } = null!;
        public decimal Price { get; set; }
    }

    private class SpecialProduct : Product;

    private class Dogegory
    {
        public string Id { get; set; } = null!;
    }

    private class Location
    {
        public int Id { get; set; }
        public string Planet { get; set; } = null!;
    }

    private class Place
    {
        public int Id { get; set; }
        public Coordinate Origin { get; set; } = null!;
        public Coordinate Destination { get; set; } = null!;
    }

    private class Pin
    {
        public int Id { get; set; }
        public Coordinate At { get; set; } = null!;
    }

    private class Coordinate
    {
        public int Latitude { get; set; }
        public int Longitude { get; set; }
    }

    private static IModel BuildModel()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        builder.Entity<Product>().HasOne<Category>().WithOne()
            .HasForeignKey<Product>(e => e.DependentId)
            .HasPrincipalKey<Category>(e => e.PrincipalId);

        builder.Entity<Widget>()
            .HasOne(e => e.ParentWidget)
            .WithMany(e => e.ChildWidgets)
            .HasForeignKey(e => e.ParentWidgetId);

        builder.Entity<Category>();

        builder.Entity<Dogegory>();

        builder.Entity<Location>();

        return builder.Model.FinalizeModel();
    }

    private static IModel BuildModelWithDuplicateComplexType()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        builder.Entity<Place>(b =>
        {
            b.Property<string>("Note");
            b.ComplexProperty(e => e.Origin);
            b.ComplexProperty(e => e.Destination);
        });

        builder.Entity<Pin>(b => b.ComplexProperty(e => e.At));

        builder.Entity<Location>();

        return builder.Model.FinalizeModel();
    }

    private static IModel BuildModelWithSharedType()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        // Reuse Category as the CLR type for two shared-type entities so the model has a shared-type
        // sub-map to exercise (Category is not used as a regular entity type in this model).
        builder.SharedTypeEntity<Category>("SharedCategoryA");
        builder.SharedTypeEntity<Category>("SharedCategoryB");

        return builder.Model.FinalizeModel();
    }
}
