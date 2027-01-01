// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.ChangeTracking.Internal;

public class InternalComplexEntryTest
{
    [Theory, InlineData(EntityState.Unchanged), InlineData(EntityState.Modified), InlineData(EntityState.Added),
     InlineData(EntityState.Deleted)]
    public void Complex_entry_can_change_state(EntityState entityState)
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();

        var blog = new Blog
        {
            Tags =
            [
                new Tag { Name = "Tag0" },
                new Tag { Name = "Tag1" },
                new Tag { Name = "Tag2" }
            ]
        };
        var entityEntry = stateManager.GetOrCreateEntry(blog);

        Assert.All(entityEntry.GetComplexCollectionEntries(complexProperty), Assert.Null);
        Assert.All(entityEntry.GetComplexCollectionOriginalEntries(complexProperty), Assert.Null);

        entityEntry.SetEntityState(entityState);
        var complexEntry = entityState == EntityState.Deleted
            ? entityEntry.GetComplexCollectionOriginalEntry(complexProperty, 1)
            : entityEntry.GetComplexCollectionEntry(complexProperty, 1);

        var _ = complexEntry.ToString();

        if (entityState == EntityState.Added)
        {
            Assert.Equal(-1, complexEntry.OriginalOrdinal);
            Assert.All(entityEntry.GetComplexCollectionOriginalEntries(complexProperty), Assert.Null);
        }
        else
        {
            Assert.Equal(1, complexEntry.OriginalOrdinal);
            Assert.Same(complexEntry, entityEntry.GetComplexCollectionOriginalEntries(complexProperty)[1]);
        }

        if (entityState == EntityState.Deleted)
        {
            Assert.Equal(-1, complexEntry.Ordinal);
            Assert.Equal([-1], complexEntry.GetOrdinals());
            Assert.All(entityEntry.GetComplexCollectionEntries(complexProperty), Assert.Null);
        }
        else
        {
            Assert.Equal(1, complexEntry.Ordinal);
            Assert.Equal([1], complexEntry.GetOrdinals());
            Assert.Same(complexEntry, entityEntry.GetComplexCollectionEntries(complexProperty)[1]);
        }

        Assert.Equal(entityState, complexEntry.EntityState);
        Assert.Same(entityEntry, complexEntry.ContainingEntry);
        Assert.Same(entityEntry, complexEntry.EntityEntry);
        Assert.Same(stateManager, complexEntry.StateManager);
        Assert.Same(complexProperty.ComplexType, complexEntry.ComplexType);
        Assert.Same(complexProperty, complexEntry.ComplexProperty);
        Assert.Equal(entityState != EntityState.Unchanged, entityEntry.IsModified(complexProperty));

        if (entityState == EntityState.Added)
        {
            return;
        }

        var tag = blog.Tags[1];
        blog.Tags.RemoveAt(1);
        complexEntry.SetEntityState(EntityState.Deleted);

        Assert.Equal(EntityState.Deleted, complexEntry.EntityState);
        Assert.Equal(entityState == EntityState.Unchanged ? EntityState.Modified : entityState, entityEntry.EntityState);
        Assert.Equal(-1, complexEntry.Ordinal);
        Assert.Equal(1, complexEntry.OriginalOrdinal);
        Assert.DoesNotContain(complexEntry, entityEntry.GetComplexCollectionEntries(complexProperty));
        Assert.Same(complexEntry, entityEntry.GetComplexCollectionOriginalEntries(complexProperty)[complexEntry.OriginalOrdinal]);
        Assert.Equal(
            entityState == EntityState.Deleted ? [-1, -1, -1] : [0, -1, 1],
            entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal(
            entityState == EntityState.Deleted ? [null, null, null] : [0, 2],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.True(entityEntry.IsModified(complexProperty));

        if (entityState == EntityState.Deleted)
        {
            return;
        }

        blog.Tags.Insert(1, tag);
        complexEntry.Ordinal = 1;
        complexEntry.SetEntityState(EntityState.Modified);

        Assert.Equal(EntityState.Modified, complexEntry.EntityState);
        Assert.Equal(entityState == EntityState.Unchanged ? EntityState.Modified : entityState, entityEntry.EntityState);
        Assert.Equal(1, complexEntry.Ordinal);
        Assert.Equal(1, complexEntry.OriginalOrdinal);
        Assert.Same(complexEntry, entityEntry.GetComplexCollectionEntries(complexProperty)[complexEntry.Ordinal]!);
        Assert.Same(complexEntry, entityEntry.GetComplexCollectionOriginalEntries(complexProperty)[complexEntry.OriginalOrdinal]);
        Assert.Equal([0, 1, 2], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 1, 2], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.True(entityEntry.IsModified(complexProperty));

        var originalTags = blog.Tags.ToList();
        originalTags.RemoveAt(1);
        entityEntry.SetOriginalValue(complexProperty, originalTags);
        complexEntry = entityEntry.GetComplexCollectionEntry(complexProperty, 1);

        Assert.Equal(EntityState.Added, complexEntry.EntityState);
        Assert.Equal(entityState == EntityState.Unchanged ? EntityState.Modified : entityState, entityEntry.EntityState);
        Assert.Equal(1, complexEntry.Ordinal);
        Assert.Equal(-1, complexEntry.OriginalOrdinal);
        Assert.Same(complexEntry, entityEntry.GetComplexCollectionEntries(complexProperty)[complexEntry.Ordinal]!);
        Assert.DoesNotContain(complexEntry, entityEntry.GetComplexCollectionOriginalEntries(complexProperty));
        Assert.Equal([0, 2], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, -1, 1], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.True(entityEntry.IsModified(complexProperty));

        entityEntry.SetOriginalValue(complexProperty, blog.Tags.ToList());

        Assert.Equal(EntityState.Unchanged, complexEntry.EntityState);
        Assert.Equal(entityState, entityEntry.EntityState);
        Assert.Equal(1, complexEntry.Ordinal);
        Assert.Equal(1, complexEntry.OriginalOrdinal);
        Assert.Same(complexEntry, entityEntry.GetComplexCollectionEntries(complexProperty)[complexEntry.Ordinal]!);
        Assert.Same(complexEntry, entityEntry.GetComplexCollectionOriginalEntries(complexProperty)[complexEntry.OriginalOrdinal]);
        Assert.Equal([0, 1, 2], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 1, 2], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal(entityState == EntityState.Modified, entityEntry.IsModified(complexProperty));

        complexEntry.SetEntityState(EntityState.Detached);

        Assert.Equal(EntityState.Detached, complexEntry.EntityState);
        Assert.Equal(entityState, entityEntry.EntityState);
        Assert.Equal(1, complexEntry.Ordinal);
        Assert.Equal(1, complexEntry.OriginalOrdinal);
        Assert.DoesNotContain(complexEntry, entityEntry.GetComplexCollectionEntries(complexProperty));
        Assert.DoesNotContain(complexEntry, entityEntry.GetComplexCollectionOriginalEntries(complexProperty));
        Assert.Equal([0, null, 2], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, null, 2], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));

        Assert.Equal(entityState == EntityState.Modified, entityEntry.IsModified(complexProperty));
    }

    [Fact]
    public void Multiple_complex_entries_state_changes_maintain_correct_ordinals()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();

        var blog = new Blog
        {
            Tags =
            [
                new Tag { Name = "Tag0" },
                new Tag { Name = "Tag1" },
                new Tag { Name = "Tag2" },
                new Tag { Name = "Tag3" },
                new Tag { Name = "Tag4" }
            ]
        };

        var originalTags = blog.Tags.ToList();
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        Assert.False(entityEntry.IsModified(complexProperty));

        var entry1 = entityEntry.GetComplexCollectionEntry(complexProperty, 1);
        var entry3 = entityEntry.GetComplexCollectionEntry(complexProperty, 3);
        var tag3 = blog.Tags[3];
        blog.Tags.RemoveAt(3);
        var tag1 = blog.Tags[1];
        blog.Tags.RemoveAt(1);
        entry3.SetEntityState(EntityState.Deleted);
        entry1.SetEntityState(EntityState.Deleted);

        Assert.Equal([0, 1, 2], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 2, 4], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal([0, -1, 1, -1, 2], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 1, 2, 3, 4], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Unchanged, EntityState.Unchanged],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Deleted, EntityState.Unchanged, EntityState.Deleted, EntityState.Unchanged],
            entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e!.EntityState));
        Assert.True(entityEntry.IsModified(complexProperty));

        blog.Tags.Insert(1, tag1);
        entry1.Ordinal = 1;
        entry1.SetEntityState(EntityState.Unchanged);

        Assert.Equal([0, 1, 2, 3], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 1, 2, 4], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal([0, 1, 2, -1, 3], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 1, 2, 3, 4], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Unchanged, EntityState.Unchanged, EntityState.Unchanged],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Unchanged, EntityState.Unchanged, EntityState.Deleted, EntityState.Unchanged],
            entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e!.EntityState));
        Assert.True(entityEntry.IsModified(complexProperty));

        originalTags.RemoveAt(1);
        entityEntry.SetOriginalValue(complexProperty, originalTags);

        Assert.Equal([0, 1, 2, 3], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 2, 1, 3], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal([0, 2, 1, 3], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 1, 2, 3], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Modified, EntityState.Unchanged, EntityState.Unchanged],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Unchanged, EntityState.Modified, EntityState.Unchanged],
            entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e!.EntityState));
        Assert.True(entityEntry.IsModified(complexProperty));

        entry1.Ordinal = 1;
        blog.Tags.Insert(1, tag3);
        entry1.SetEntityState(EntityState.Added);

        Assert.Equal([0, 1, 2, 3, 4], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, -1, 2, 1, 3], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal([0, 3, 2, 4], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
        Assert.Equal([0, 1, 2, 3], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Added, EntityState.Modified, EntityState.Unchanged, EntityState.Unchanged],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Unchanged, EntityState.Modified, EntityState.Unchanged],
            entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e!.EntityState));
        Assert.True(entityEntry.IsModified(complexProperty));
    }

    [Fact]
    public void Can_change_entity_state_from_Deleted_to_Unchanged_with_complex_collection()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();

        var blog = new Blog
        {
            Tags =
            [
                new Tag { Name = "Tag0" },
                new Tag { Name = "Tag1" },
                new Tag { Name = "Tag2" }
            ]
        };
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        // Simulate soft delete pattern: set to Deleted then back to Unchanged
        entityEntry.SetEntityState(EntityState.Deleted);
        Assert.Equal(EntityState.Deleted, entityEntry.EntityState);

        // This should not throw an exception about invalid ordinal
        entityEntry.SetEntityState(EntityState.Unchanged);
        Assert.Equal(EntityState.Unchanged, entityEntry.EntityState);

        // Verify complex collection entries are still accessible
        var entries = entityEntry.GetComplexCollectionEntries(complexProperty);
        Assert.Equal(3, entries.Count);
        Assert.NotNull(entries[0]);
        Assert.NotNull(entries[1]);
        Assert.NotNull(entries[2]);
        Assert.Equal(0, entries[0]!.Ordinal);
        Assert.Equal(1, entries[1]!.Ordinal);
        Assert.Equal(2, entries[2]!.Ordinal);
    }

    [Theory, InlineData(EntityState.Unchanged), InlineData(EntityState.Modified), InlineData(EntityState.Added),
     InlineData(EntityState.Deleted)]
    public void Complex_collection_detects_additions_and_deletions(EntityState entityState)
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var blog = new Blog
        {
            Tags =
            [
                new Tag { Name = "Unchanged1", Priority = 1 },
                new Tag { Name = "ToDelete1", Priority = 2 },
                new Tag { Name = "ToModify1", Priority = 3 },
                new Tag { Name = "Unchanged2", Priority = 4 },
                new Tag { Name = "ToDelete2", Priority = 5 },
                new Tag { Name = "ToModify2", Priority = 6 },
                new Tag { Name = "Unchanged3", Priority = 7 }
            ]
        };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(entityState);

        blog.Tags[2]!.Name = "Modified1";
        blog.Tags[5]!.Name = "Modified2";
        blog.Tags.RemoveAt(1);
        blog.Tags.RemoveAt(3);
        blog.Tags.Insert(1, new Tag { Name = "Added1", Priority = 1 });
        blog.Tags.Insert(5, new Tag { Name = "Added2", Priority = 4 });
        changeDetector.DetectChanges(entityEntry);

        if (entityState == EntityState.Added)
        {
            Assert.Equal(
                [-1, -1, -1, -1, -1, -1, -1], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
            Assert.All(entityEntry.GetComplexCollectionEntries(complexProperty), e => Assert.Equal(EntityState.Added, e!.EntityState));
        }
        else if (entityState == EntityState.Deleted)
        {
            Assert.Equal(
                [-1, -1, -1, -1, -1, -1, -1], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
            Assert.All(
                entityEntry.GetComplexCollectionOriginalEntries(complexProperty), e => Assert.Equal(EntityState.Deleted, e!.EntityState));
        }
        else
        {
            Assert.Equal([0, 1, 2, 3, 5, 4, 6], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e?.OriginalOrdinal));
            Assert.Equal([0, 1, 2, 3, 5, 4, 6], entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e?.Ordinal));
            Assert.Equal(
                [
                    entityState, EntityState.Modified, EntityState.Modified, entityState, EntityState.Modified, EntityState.Modified,
                    entityState
                ],
                entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
            Assert.Equal(
                [
                    entityState, EntityState.Modified, EntityState.Modified, entityState, EntityState.Modified, EntityState.Modified,
                    entityState
                ],
                entityEntry.GetComplexCollectionOriginalEntries(complexProperty).Select(e => e!.EntityState));
        }

        Assert.True(entityEntry.IsModified(complexProperty));
    }

    [Fact]
    public void Complex_collection_detects_reference_change_as_modified()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var tag2 = new Tag { Name = "Tag2", Priority = 2 };
        var tag3 = new Tag { Name = "Tag3", Priority = 3 };

        var blog = new Blog { Tags = [tag1, tag2] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        blog.Tags.Remove(tag1);
        blog.Tags.Insert(0, tag3);

        changeDetector.DetectChanges(entityEntry);

        var addedEntry = entityEntry.GetComplexCollectionEntry(complexProperty, 0);
        Assert.Equal(EntityState.Modified, addedEntry.EntityState);
        var deletedEntry = entityEntry.GetComplexCollectionOriginalEntry(complexProperty, 0);
        Assert.Same(addedEntry, deletedEntry);

        Assert.True(entityEntry.IsModified(complexProperty));
    }

    [Fact]
    public void Complex_collection_detects_property_modifications()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var tag2 = new Tag { Name = "Tag2", Priority = 2 };

        var blog = new Blog { Tags = [tag1, tag2] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        tag1.Name = "Modified Tag1";

        changeDetector.DetectChanges(entityEntry);

        var allEntries = entityEntry.GetComplexCollectionEntries(complexProperty);
        Assert.Equal([0, 1], allEntries.Select(e => e!.OriginalOrdinal));
        Assert.Equal([EntityState.Modified, EntityState.Unchanged], allEntries.Select(e => e!.EntityState));
    }

    [Fact]
    public void Complex_collection_detects_reordering_without_modification()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var tag2 = new Tag { Name = "Tag2", Priority = 2 };
        var tag3 = new Tag { Name = "Tag3", Priority = 3 };
        var tag4 = new Tag { Name = "Tag4", Priority = 4 };

        var blog = new Blog { Tags = [tag1, tag2, tag3] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        Assert.False(entityEntry.IsModified(complexProperty));

        blog.Tags.Clear();
        blog.Tags.AddRange([tag4, tag3, tag1, tag2]);

        changeDetector.DetectChanges(entityEntry);

        Assert.Equal([-1, 2, 0, 1], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Added, EntityState.Unchanged, EntityState.Unchanged, EntityState.Unchanged],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
        Assert.True(entityEntry.IsModified(complexProperty));
    }

    [Fact]
    public void Complex_collection_detects_reordering_after_removal_and_addition()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var tag2 = new Tag { Name = "Tag2", Priority = 2 };
        var tag3 = new Tag { Name = "Tag3", Priority = 3 };

        var blog = new Blog { Tags = [tag1, tag2] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        // tag1 moves after the slot of the added tag3, which still holds its entry
        blog.Tags.Remove(tag2);
        blog.Tags.Add(tag3);
        blog.Tags.Reverse();

        changeDetector.DetectChanges(entityEntry);

        Assert.Equal([1, 0], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Modified, EntityState.Unchanged],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
        Assert.True(entityEntry.IsModified(complexProperty));
    }

    [Fact]
    public void Complex_collection_detects_elements_replaced_with_nulls_as_modified()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var tag2 = new Tag { Name = "Tag2", Priority = 2 };
        var tag3 = new Tag { Name = "Tag3", Priority = 3 };

        var blog = new Blog { Tags = [tag1, tag2, tag3] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        blog.Tags[2] = blog.Tags[1];
        blog.Tags[1] = null;
        blog.Tags.Add(null);

        changeDetector.DetectChanges(entityEntry);

        Assert.Equal([0, 2, 1, -1], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Modified, EntityState.Unchanged, EntityState.Added],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
    }

    [Fact]
    public void Complex_collection_detects_null_elements_being_replaced_as_modified()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var blog = new Blog { Tags = [tag1, null!] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        blog.Tags[1] = new Tag { Name = "Tag2", Priority = 2 };

        changeDetector.DetectChanges(entityEntry);

        Assert.Equal([0, 1], entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.OriginalOrdinal));
        Assert.Equal(
            [EntityState.Unchanged, EntityState.Modified],
            entityEntry.GetComplexCollectionEntries(complexProperty).Select(e => e!.EntityState));
    }

    [Fact]
    public void Complex_collection_detects_moved_replaced_null_elements_as_modified()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var blog = new Blog { Tags = [tag1, null!] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        blog.Tags[1] = new Tag { Name = "Tag2", Priority = 2 };
        blog.Tags.Insert(0, new Tag { Name = "Tag0", Priority = 0 });

        changeDetector.DetectChanges(entityEntry);

        var allEntries = entityEntry.GetComplexCollectionEntries(complexProperty);
        if (allEntries[0]!.EntityState == EntityState.Added)
        {
            Assert.Equal([-1, 0, 1], allEntries.Select(e => e!.OriginalOrdinal));
            Assert.Equal([EntityState.Added, EntityState.Unchanged, EntityState.Modified], allEntries.Select(e => e!.EntityState));
        }
        else
        {
            Assert.Equal([1, 0, -1], allEntries.Select(e => e!.OriginalOrdinal));
            Assert.Equal([EntityState.Modified, EntityState.Unchanged, EntityState.Added], allEntries.Select(e => e!.EntityState));
        }
    }

    [Fact]
    public void Complex_collection_detects_moved_null_elements_and_replaced_instances_as_unchanged()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var tag1 = new Tag { Name = "Tag1", Priority = 1 };
        var blog = new Blog { Tags = [tag1, null!] };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        blog.Tags[0] = new Tag { Name = tag1.Name, Priority = tag1.Priority };
        blog.Tags[1] = null;
        blog.Tags.Insert(0, new Tag { Name = "Tag0", Priority = 0 });

        changeDetector.DetectChanges(entityEntry);

        var allEntries = entityEntry.GetComplexCollectionEntries(complexProperty);
        if (allEntries[0]!.EntityState == EntityState.Added)
        {
            Assert.Equal([-1, 0, 1], allEntries.Select(e => e!.OriginalOrdinal));
            Assert.Equal([EntityState.Added, EntityState.Unchanged, EntityState.Modified], allEntries.Select(e => e!.EntityState));
        }
        else
        {
            Assert.Equal([1, 0, -1], allEntries.Select(e => e!.OriginalOrdinal));
            Assert.Equal([EntityState.Modified, EntityState.Unchanged, EntityState.Added], allEntries.Select(e => e!.EntityState));
        }
    }

    [Fact]
    public void Complex_collection_throws_when_not_initialized()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();

        var blog = new Blog { Tags = null! };
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        Assert.Equal(
            CoreStrings.ComplexCollectionNotInitialized(nameof(Blog), nameof(Blog.Tags)),
            Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionEntry(complexProperty, 0)).Message);
    }

    [Fact]
    public void GetEntry_throws_when_accessing_original_ordinal_on_added_entity()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var blog = new Blog { Tags = [new Tag { Name = "Test1" }, new Tag { Name = "Test2" }] };
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Added);

        Assert.Equal(
            CoreStrings.ComplexCollectionOriginalEntryAddedEntity(0, "Blog", "Tags"),
            Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionOriginalEntry(complexProperty, 0)).Message);

        Assert.Equal(
            CoreStrings.ComplexCollectionEntryOrdinalReadOnly("Blog", "Tags"),
            Assert.Throws<InvalidOperationException>(() =>
                entityEntry.GetComplexCollectionEntry(complexProperty, 0).Ordinal = 1).Message);
    }

    [Fact]
    public void GetEntry_throws_when_accessing_original_entries_that_were_originally_null()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();

        var blog = new Blog { Tags = null! };
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);
        blog.Tags = [new Tag { Name = "Test" }];
        entityEntry[complexProperty] = blog.Tags;

        var ex = Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionOriginalEntry(complexProperty, 0));
        Assert.Equal(CoreStrings.ComplexCollectionEntryOriginalNull("Blog", "Tags"), ex.Message);
    }

    [Fact]
    public void GetEntry_throws_when_accessing_invalid_original_ordinal()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();

        var blog = new Blog { Tags = [new Tag { Name = "Test" }] };
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);
        var ex = Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionOriginalEntry(complexProperty, -1));
        Assert.Equal(CoreStrings.ComplexCollectionEntryOriginalOrdinalInvalid(-1, "Blog", "Tags", 1), ex.Message);

        ex = Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionOriginalEntry(complexProperty, 5));
        Assert.Equal(CoreStrings.ComplexCollectionEntryOriginalOrdinalInvalid(5, "Blog", "Tags", 1), ex.Message);
    }

    [Fact]
    public void GetEntry_throws_when_accessing_ordinal_on_deleted_entity()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var blog = new Blog { Tags = [new Tag { Name = "Test1" }, new Tag { Name = "Test2" }] };
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Deleted);

        Assert.Equal(
            CoreStrings.ComplexCollectionEntryDeletedEntity(0, "Blog", "Tags"),
            Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionEntry(complexProperty, 0)).Message);

        Assert.Equal(
            CoreStrings.ComplexCollectionEntryOriginalOrdinalReadOnly("Blog", "Tags"),
            Assert.Throws<InvalidOperationException>(() =>
                entityEntry.GetComplexCollectionOriginalEntry(complexProperty, 0).OriginalOrdinal = 1).Message);
    }

    [Fact]
    public void GetEntry_throws_when_accessing_invalid_current_ordinal()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var complexProperty = entityType.FindComplexProperty(nameof(Blog.Tags))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();

        var blog = new Blog { Tags = [new Tag { Name = "Test" }] };
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        var ex = Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionEntry(complexProperty, -1));
        Assert.Equal(CoreStrings.ComplexCollectionEntryOrdinalInvalid(-1, "Blog", "Tags", 1), ex.Message);

        ex = Assert.Throws<InvalidOperationException>(() => entityEntry.GetComplexCollectionEntry(complexProperty, 5));
        Assert.Equal(CoreStrings.ComplexCollectionEntryOrdinalInvalid(5, "Blog", "Tags", 1), ex.Message);
    }

    [Fact]
    public void DetectChanges_detects_changes_in_nested_complex_collections()
    {
        var model = CreateModelWithNestedComplexCollections();
        var entityType = model.FindEntityType(typeof(BlogWithNested))!;

        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var blog = new BlogWithNested
        {
            NestedJson = new NestedJson
            {
                Item = new NestedItem { Name = "foo" },
                Items =
                [
                    new NestedItem { Name = "bar" },
                    new NestedItem { Name = "baz" }
                ]
            }
        };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        Assert.Equal(EntityState.Unchanged, entityEntry.EntityState);

        // Replace the NestedJson with a new instance that has a modified Items collection
        blog.NestedJson = blog.NestedJson with
        {
            Items =
            [
                new NestedItem { Name = "bar1" },
                new NestedItem { Name = "baz" },
                new NestedItem { Name = "new-bar" }
            ]
        };

        // DetectChanges should detect the change in the nested complex collection
        changeDetector.DetectChanges(stateManager);

        Assert.Equal(EntityState.Modified, entityEntry.EntityState);

        var nestedJson = new EntityEntry<BlogWithNested>(entityEntry).ComplexProperty(b => b.NestedJson);
        var items = nestedJson.ComplexCollection(j => j.Items);
        Assert.Equal(3, items.CurrentValue!.Count);
        Assert.Equal(EntityState.Modified, items[0].State);
        Assert.Equal(EntityState.Unchanged, items[1].State);
        Assert.Equal(EntityState.Added, items[2].State);
    }

    [Fact]
    public void Entity_can_be_marked_modified_after_nested_complex_collection_shrinks()
    {
        var model = CreateModelWithNestedComplexCollection();
        var complexProperty = model.FindEntityType(typeof(BlogWithNestedCollection))!
            .FindComplexProperty(nameof(BlogWithNestedCollection.Items))!;
        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var blog = new BlogWithNestedCollection
        {
            Items =
            [
                new NestedCollectionItem { Name = "foo" },
                new NestedCollectionItem
                {
                    Name = "bar",
                    NestedItems = [new NestedItem { Name = "baz" }]
                }
            ]
        };

        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        blog.Items = [new NestedCollectionItem { Name = "foo" }];

        entityEntry.SetEntityState(EntityState.Modified);

        Assert.Equal(EntityState.Modified, entityEntry.EntityState);

        changeDetector.DetectChanges(stateManager);

        Assert.Equal(EntityState.Deleted, entityEntry.GetComplexCollectionOriginalEntry(complexProperty, 1).EntityState);
    }

    [Theory] // #40243
    [InlineData(nameof(OptionalDetails.Tags), 1)]
    [InlineData(nameof(OptionalDetails.Tags), 3)]
    [InlineData(nameof(OptionalDetails.Items), 1)]
    [InlineData(nameof(OptionalDetails.Items), 3)]
    public void Can_reject_changes_after_null_complex_property_with_collection_is_set(string collectionName, int count)
    {
        var model = CreateModelWithOptionalComplexProperty();
        var entityType = model.FindEntityType(typeof(BlogWithOptional))!;
        var complexProperty = entityType.FindComplexProperty(nameof(BlogWithOptional.Optional))!
            .ComplexType.FindComplexProperty(collectionName)!;
        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        var stateManager = serviceProvider.GetRequiredService<IStateManager>();
        var changeDetector = serviceProvider.GetRequiredService<IChangeDetector>();

        var blog = new BlogWithOptional();
        var entityEntry = stateManager.GetOrCreateEntry(blog);
        entityEntry.SetEntityState(EntityState.Unchanged);

        // The second iteration checks that nothing is left over from the rejected entries
        for (var i = 0; i < 2; i++)
        {
            var names = Enumerable.Range(0, count).Select(n => $"Item{n}");
            blog.Optional = collectionName == nameof(OptionalDetails.Tags)
                ? new OptionalDetails { Tags = names.Select(n => new NestedItem { Name = n }).ToList() }
                : new OptionalDetails
                {
                    Items = names
                        .Select(n => new NestedCollectionItem { Name = n, NestedItems = [new NestedItem { Name = "Nested" }] })
                        .ToList()
                };
            changeDetector.DetectChanges(stateManager);

            Assert.Equal(EntityState.Modified, entityEntry.EntityState);
            Assert.True(entityEntry.IsModified(complexProperty));
            var complexEntries = entityEntry.GetComplexCollectionEntries(complexProperty).ToList();
            Assert.Equal(count, complexEntries.Count);
            Assert.All(complexEntries, e => Assert.Equal(EntityState.Added, e!.EntityState));

            entityEntry.SetEntityState(EntityState.Unchanged);

            Assert.Null(blog.Optional);
            Assert.Equal(EntityState.Unchanged, entityEntry.EntityState);
            Assert.False(entityEntry.IsModified(complexProperty));
            Assert.All(complexEntries, e => Assert.Equal(EntityState.Detached, e!.EntityState));
            Assert.Empty(entityEntry.GetComplexCollectionEntries(complexProperty));

            changeDetector.DetectChanges(stateManager);

            Assert.Equal(EntityState.Unchanged, entityEntry.EntityState);
        }
    }

    private static IModel CreateModel()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<Blog>(eb =>
        {
            eb.ComplexProperty(e => e.Details);
            eb.ComplexCollection(e => e.Tags);
            eb.ComplexCollection(e => e.OtherTags);
        });

        return modelBuilder.FinalizeModel();
    }

    private static IModel CreateModelWithNestedComplexCollection()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<BlogWithNestedCollection>(
            b => b.ComplexCollection(
                e => e.Items,
                b => b.ComplexCollection(e => e.NestedItems)));

        return modelBuilder.FinalizeModel();
    }

    private static IModel CreateModelWithOptionalComplexProperty()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<BlogWithOptional>(
            b => b.ComplexProperty(
                e => e.Optional,
                b =>
                {
                    b.ComplexCollection(e => e.Tags);
                    b.ComplexCollection(e => e.Items, b => b.ComplexCollection(e => e.NestedItems));
                }));

        return modelBuilder.FinalizeModel();
    }

    private static IModel CreateModelWithNestedComplexCollections()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<BlogWithNested>(eb =>
        {
            eb.ComplexProperty(
                e => e.NestedJson, b =>
                {
                    b.ComplexProperty(a => a.Item);
                    b.ComplexCollection(a => a.Items);
                });
        });

        return modelBuilder.FinalizeModel();
    }

    private class Blog
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public BlogDetails Details { get; set; } = new();
        public List<Tag?> Tags { get; set; } = [];
        public List<Tag?> OtherTags { get; set; } = [];
    }

    private class BlogDetails
    {
        public string Description { get; set; } = "";
        public DateTime CreatedDate { get; set; }
    }

    private class Tag
    {
        public string Name { get; set; } = "";
        public int Priority { get; set; }
    }

    private class Category
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
    }

    private class BlogWithNested
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public NestedJson NestedJson { get; set; } = new();
    }

    private class BlogWithNestedCollection
    {
        public int Id { get; set; }
        public List<NestedCollectionItem> Items { get; set; } = [];
    }

    private class BlogWithOptional
    {
        public int Id { get; set; }
        public OptionalDetails? Optional { get; set; }
    }

    private class OptionalDetails
    {
        public List<NestedItem> Tags { get; set; } = [];
        public List<NestedCollectionItem> Items { get; set; } = [];
    }

    private class NestedCollectionItem
    {
        public string Name { get; set; } = "";
        public List<NestedItem> NestedItems { get; set; } = [];
    }

    private record NestedJson
    {
        public NestedItem Item { get; init; } = new();
        public List<NestedItem> Items { get; init; } = [];
    }

    private record NestedItem
    {
        public string Name { get; init; } = "";
    }
}
