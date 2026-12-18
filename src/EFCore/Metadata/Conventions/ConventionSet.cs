// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     Represents a set of conventions used to build a model.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
/// </remarks>
public class ConventionSet
{
    /// <summary>
    ///     Conventions to run to setup the initial model.
    /// </summary>
    public virtual List<IModelInitializedConvention> ModelInitializedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when model building is completed.
    /// </summary>
    public virtual List<IModelFinalizingConvention> ModelFinalizingConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when model validation is completed.
    /// </summary>
    public virtual List<IModelFinalizedConvention> ModelFinalizedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is set or removed on a model.
    /// </summary>
    public virtual List<IModelAnnotationChangedConvention> ModelAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is set or removed on an entity type.
    /// </summary>
    public virtual List<IModelEmbeddedDiscriminatorNameConvention> ModelEmbeddedDiscriminatorNameConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a type is ignored.
    /// </summary>
    public virtual List<ITypeIgnoredConvention> TypeIgnoredConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an entity type is added to the model.
    /// </summary>
    public virtual List<IEntityTypeAddedConvention> EntityTypeAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an entity type is removed.
    /// </summary>
    public virtual List<IEntityTypeRemovedConvention> EntityTypeRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a property is ignored.
    /// </summary>
    public virtual List<IEntityTypeMemberIgnoredConvention> EntityTypeMemberIgnoredConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a discriminator property is set.
    /// </summary>
    public virtual List<IDiscriminatorPropertySetConvention> DiscriminatorPropertySetConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the base entity type is changed.
    /// </summary>
    public virtual List<IEntityTypeBaseTypeChangedConvention> EntityTypeBaseTypeChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a primary key is changed.
    /// </summary>
    public virtual List<IEntityTypePrimaryKeyChangedConvention> EntityTypePrimaryKeyChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is set or removed on an entity type.
    /// </summary>
    public virtual List<IEntityTypeAnnotationChangedConvention> EntityTypeAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a property is ignored.
    /// </summary>
    public virtual List<IComplexTypeMemberIgnoredConvention> ComplexTypeMemberIgnoredConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is set or removed on a complex type.
    /// </summary>
    public virtual List<IComplexTypeAnnotationChangedConvention> ComplexTypeAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an entity type is added to the model.
    /// </summary>
    public virtual List<IComplexPropertyAddedConvention> ComplexPropertyAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an entity type is removed.
    /// </summary>
    public virtual List<IComplexPropertyRemovedConvention> ComplexPropertyRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the nullability of a property is changed.
    /// </summary>
    public virtual List<IComplexPropertyNullabilityChangedConvention> ComplexPropertyNullabilityChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the field of a property is changed.
    /// </summary>
    public virtual List<IComplexPropertyFieldChangedConvention> ComplexPropertyFieldChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is set or removed on a complex property.
    /// </summary>
    public virtual List<IComplexPropertyAnnotationChangedConvention> ComplexPropertyAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a foreign key is added.
    /// </summary>
    public virtual List<IForeignKeyAddedConvention> ForeignKeyAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a foreign key is removed.
    /// </summary>
    public virtual List<IForeignKeyRemovedConvention> ForeignKeyRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the principal end of a relationship is configured.
    /// </summary>
    public virtual List<IForeignKeyPrincipalEndChangedConvention> ForeignKeyPrincipalEndChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the properties or the principal key of a foreign key are changed.
    /// </summary>
    public virtual List<IForeignKeyPropertiesChangedConvention> ForeignKeyPropertiesChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the uniqueness of a foreign key is changed.
    /// </summary>
    public virtual List<IForeignKeyUniquenessChangedConvention> ForeignKeyUniquenessChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the requiredness of a foreign key is changed.
    /// </summary>
    public virtual List<IForeignKeyRequirednessChangedConvention> ForeignKeyRequirednessChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the constrainedness of a foreign key is changed.
    /// </summary>
    public virtual List<IForeignKeyConstrainednessChangedConvention> ForeignKeyConstrainednessChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the requiredness of a foreign key is changed.
    /// </summary>
    public virtual List<IForeignKeyDependentRequirednessChangedConvention> ForeignKeyDependentRequirednessChangedConventions { get; }
        = [];

    /// <summary>
    ///     Conventions to run when the ownership of a foreign key is changed.
    /// </summary>
    public virtual List<IForeignKeyOwnershipChangedConvention> ForeignKeyOwnershipChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is changed on a foreign key.
    /// </summary>
    public virtual List<IForeignKeyAnnotationChangedConvention> ForeignKeyAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a navigation is set to <see langword="null" /> on a foreign key.
    /// </summary>
    public virtual List<IForeignKeyNullNavigationSetConvention> ForeignKeyNullNavigationSetConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a navigation property is added.
    /// </summary>
    public virtual List<INavigationAddedConvention> NavigationAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the backing field for a navigation is changed.
    /// </summary>
    public virtual List<INavigationFieldChangedConvention> NavigationFieldChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is changed on a navigation property.
    /// </summary>
    public virtual List<INavigationAnnotationChangedConvention> NavigationAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a navigation property is removed.
    /// </summary>
    public virtual List<INavigationRemovedConvention> NavigationRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a skip navigation property is added.
    /// </summary>
    public virtual List<ISkipNavigationAddedConvention> SkipNavigationAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is changed on a skip navigation property.
    /// </summary>
    public virtual List<ISkipNavigationAnnotationChangedConvention> SkipNavigationAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a skip navigation foreign key is changed.
    /// </summary>
    public virtual List<ISkipNavigationForeignKeyChangedConvention> SkipNavigationForeignKeyChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a skip navigation inverse is changed.
    /// </summary>
    public virtual List<ISkipNavigationInverseChangedConvention> SkipNavigationInverseChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a skip navigation property is removed.
    /// </summary>
    public virtual List<ISkipNavigationRemovedConvention> SkipNavigationRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a trigger property is added.
    /// </summary>
    public virtual List<ITriggerAddedConvention> TriggerAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a trigger property is removed.
    /// </summary>
    public virtual List<ITriggerRemovedConvention> TriggerRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a key is added.
    /// </summary>
    public virtual List<IKeyAddedConvention> KeyAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a key is removed.
    /// </summary>
    public virtual List<IKeyRemovedConvention> KeyRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is changed on a key.
    /// </summary>
    public virtual List<IKeyAnnotationChangedConvention> KeyAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an index is added.
    /// </summary>
    public virtual List<IIndexAddedConvention> IndexAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an index is removed.
    /// </summary>
    public virtual List<IIndexRemovedConvention> IndexRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the uniqueness of an index is changed.
    /// </summary>
    public virtual List<IIndexUniquenessChangedConvention> IndexUniquenessChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the sort order of an index is changed.
    /// </summary>
    public virtual List<IIndexSortOrderChangedConvention> IndexSortOrderChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is changed on an index.
    /// </summary>
    public virtual List<IIndexAnnotationChangedConvention> IndexAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a property is added.
    /// </summary>
    public virtual List<IPropertyAddedConvention> PropertyAddedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the nullability of a property is changed.
    /// </summary>
    public virtual List<IPropertyNullabilityChangedConvention> PropertyNullabilityChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the auto-load value of a property is changed.
    /// </summary>
    public virtual List<IPropertyAutoLoadChangedConvention> PropertyAutoLoadChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the field of a property is changed.
    /// </summary>
    public virtual List<IPropertyFieldChangedConvention> PropertyFieldChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is changed on a property.
    /// </summary>
    public virtual List<IPropertyAnnotationChangedConvention> PropertyAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when a property is removed.
    /// </summary>
    public virtual List<IPropertyRemovedConvention> PropertyRemovedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when the nullability of the element of a collection is changed.
    /// </summary>
    public virtual List<IElementTypeNullabilityChangedConvention> ElementTypeNullabilityChangedConventions { get; } = [];

    /// <summary>
    ///     Conventions to run when an annotation is changed on the element of a collection.
    /// </summary>
    public virtual List<IElementTypeAnnotationChangedConvention> ElementTypeAnnotationChangedConventions { get; } = [];

    /// <summary>
    ///     Replaces registrations of the first convention type derived from <typeparamref name="TImplementation" />,
    ///     or of that type and its base types if no derived type is registered.
    ///     Removes registrations for events the new convention does not handle and adds registrations for new events.
    /// </summary>
    /// <typeparam name="TImplementation">The type of the old convention.</typeparam>
    /// <param name="newConvention">The new convention.</param>
    public virtual void Replace<TImplementation>(TImplementation newConvention)
        where TImplementation : IConvention
    {
        if (newConvention is not null)
        {
            Replace(typeof(TImplementation), newConvention);
        }
    }

    private void Replace(Type requestedType, IConvention? newConvention)
    {
        var findState = new FindDerivedConventionState(requestedType, newConvention);
        var visitedAllLists = VisitAllConventionLists(
            findState,
            static (conventions, state) =>
            {
                state.ConventionLists.Add(conventions);
                state.DerivedType = FindDerivedType(conventions, state.RequestedType);
                return state.DerivedType == null;
            },
            static state =>
            {
                var changeState = new ConventionChangeState(state.RequestedType, null, state.NewConvention);
                foreach (var conventions in state.ConventionLists)
                {
                    ChangeConventionList(conventions, changeState);
                }
            });

        if (!visitedAllLists)
        {
            var changeState = new ConventionChangeState(requestedType, findState.DerivedType, newConvention);
            VisitAllConventionLists(
                changeState,
                static (conventions, state) =>
                {
                    ChangeConventionList(conventions, state);
                    return true;
                });
        }
    }

    private sealed class FindDerivedConventionState(Type requestedType, IConvention? newConvention)
    {
        public Type RequestedType { get; } = requestedType;
        public IConvention? NewConvention { get; } = newConvention;
        public List<IList> ConventionLists { get; } = [];
        public Type? DerivedType { get; set; }
    }

    private readonly record struct ConventionChangeState(Type RequestedType, Type? DerivedType, IConvention? NewConvention);

    private static void ChangeConventionList(IList conventions, ConventionChangeState state)
    {
        if (!ReplaceOrRemoveConvention(conventions, state.RequestedType, state.DerivedType, state.NewConvention)
            && CanContain(conventions, state.NewConvention))
        {
            conventions.Add(state.NewConvention);
        }
    }

    private bool VisitAllConventionLists<TState>(TState state, Func<IList, TState, bool> visit, Action<TState>? completed = null)
    {
        var visitedAllLists = visit(ModelInitializedConventions, state)
            && visit(ModelFinalizingConventions, state)
            && visit(ModelFinalizedConventions, state)
            && visit(ModelAnnotationChangedConventions, state)
            && visit(ModelEmbeddedDiscriminatorNameConventions, state)
            && visit(TypeIgnoredConventions, state)
            && visit(EntityTypeAddedConventions, state)
            && visit(EntityTypeRemovedConventions, state)
            && visit(EntityTypeMemberIgnoredConventions, state)
            && visit(DiscriminatorPropertySetConventions, state)
            && visit(EntityTypeBaseTypeChangedConventions, state)
            && visit(EntityTypePrimaryKeyChangedConventions, state)
            && visit(EntityTypeAnnotationChangedConventions, state)
            && visit(ComplexPropertyAddedConventions, state)
            && visit(ComplexPropertyRemovedConventions, state)
            && visit(ComplexTypeMemberIgnoredConventions, state)
            && visit(ComplexPropertyNullabilityChangedConventions, state)
            && visit(ComplexPropertyFieldChangedConventions, state)
            && visit(ComplexPropertyAnnotationChangedConventions, state)
            && visit(ComplexTypeAnnotationChangedConventions, state)
            && visit(ForeignKeyAddedConventions, state)
            && visit(ForeignKeyRemovedConventions, state)
            && visit(ForeignKeyPrincipalEndChangedConventions, state)
            && visit(ForeignKeyPropertiesChangedConventions, state)
            && visit(ForeignKeyUniquenessChangedConventions, state)
            && visit(ForeignKeyRequirednessChangedConventions, state)
            && visit(ForeignKeyConstrainednessChangedConventions, state)
            && visit(ForeignKeyDependentRequirednessChangedConventions, state)
            && visit(ForeignKeyOwnershipChangedConventions, state)
            && visit(ForeignKeyAnnotationChangedConventions, state)
            && visit(ForeignKeyNullNavigationSetConventions, state)
            && visit(NavigationAddedConventions, state)
            && visit(NavigationFieldChangedConventions, state)
            && visit(NavigationAnnotationChangedConventions, state)
            && visit(NavigationRemovedConventions, state)
            && visit(SkipNavigationAddedConventions, state)
            && visit(SkipNavigationAnnotationChangedConventions, state)
            && visit(SkipNavigationForeignKeyChangedConventions, state)
            && visit(SkipNavigationInverseChangedConventions, state)
            && visit(SkipNavigationRemovedConventions, state)
            && visit(TriggerAddedConventions, state)
            && visit(TriggerRemovedConventions, state)
            && visit(KeyAddedConventions, state)
            && visit(KeyRemovedConventions, state)
            && visit(KeyAnnotationChangedConventions, state)
            && visit(IndexAddedConventions, state)
            && visit(IndexRemovedConventions, state)
            && visit(IndexUniquenessChangedConventions, state)
            && visit(IndexSortOrderChangedConventions, state)
            && visit(IndexAnnotationChangedConventions, state)
            && visit(PropertyAddedConventions, state)
            && visit(PropertyNullabilityChangedConventions, state)
            && visit(PropertyAutoLoadChangedConventions, state)
            && visit(PropertyFieldChangedConventions, state)
            && visit(PropertyAnnotationChangedConventions, state)
            && visit(PropertyRemovedConventions, state)
            && visit(ElementTypeNullabilityChangedConventions, state)
            && visit(ElementTypeAnnotationChangedConventions, state);

        if (visitedAllLists)
        {
            completed?.Invoke(state);
        }

        return visitedAllLists;
    }

    private static Type? FindDerivedType(IList conventions, Type requestedType)
    {
        foreach (var convention in conventions)
        {
            if (convention?.GetType() is { } registeredType
                && registeredType != requestedType
                && requestedType.IsAssignableFrom(registeredType))
            {
                return registeredType;
            }
        }

        return null;
    }

    private static bool CanContain(IList conventions, object? convention)
    {
        if (convention == null)
        {
            return false;
        }

        for (var type = conventions.GetType(); type != null; type = type.BaseType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                return type.GetGenericArguments()[0].IsInstanceOfType(convention);
            }
        }

        throw new InvalidOperationException("The convention list type could not be determined.");
    }

    /// <summary>
    ///     Replaces registrations of the first convention type derived from <typeparamref name="TImplementation" />,
    ///     or of that type and its base types if no derived type is registered in the list.
    /// </summary>
    /// <typeparam name="TConvention">The type of convention being replaced.</typeparam>
    /// <typeparam name="TImplementation">The type of the old convention.</typeparam>
    /// <param name="conventionsList">The list of existing convention instances to scan.</param>
    /// <param name="newConvention">The new convention.</param>
    /// <returns><see langword="true" /> if the convention was replaced.</returns>
    public static bool Replace<TConvention, TImplementation>(
        List<TConvention> conventionsList,
        TImplementation newConvention)
        where TImplementation : TConvention
    {
        Check.NotNull(conventionsList);
        Check.NotNull(newConvention);

        return ReplaceOrRemoveConvention(conventionsList, typeof(TImplementation), newConvention);
    }

    private static bool ReplaceOrRemoveConvention(IList conventions, Type requestedType, object? newConvention)
        => ReplaceOrRemoveConvention(conventions, requestedType, FindDerivedType(conventions, requestedType), newConvention);

    private static bool ReplaceOrRemoveConvention(
        IList conventions,
        Type requestedType,
        Type? derivedType,
        object? newConvention)
    {
        var changed = false;
        var replace = CanContain(conventions, newConvention);
        for (var i = 0; i < conventions.Count; i++)
        {
            if (conventions[i]?.GetType() is { } registeredType
                && (derivedType == null ? registeredType.IsAssignableFrom(requestedType) : registeredType == derivedType))
            {
                if (replace)
                {
                    conventions[i] = newConvention;
                }
                else
                {
                    conventions.RemoveAt(i--);
                }

                changed = true;
            }
        }

        return changed;
    }

    /// <summary>
    ///     Adds a convention to the set.
    /// </summary>
    /// <param name="convention">The convention to add.</param>
    public virtual void Add(IConvention convention)
        => VisitAllConventionLists(
            convention,
            static (conventions, convention) =>
            {
                if (CanContain(conventions, convention))
                {
                    conventions.Add(convention);
                }

                return true;
            });

    /// <summary>
    ///     Adds a convention before the first convention of the given type, a base type, or a derived type.
    /// </summary>
    /// <typeparam name="TConvention">The type of convention being added.</typeparam>
    /// <param name="conventionsList">The list of existing convention instances to scan.</param>
    /// <param name="newConvention">The new convention.</param>
    /// <param name="existingConventionType">The type of the existing convention.</param>
    /// <returns><see langword="true" /> if the convention was added.</returns>
    public static bool AddBefore<TConvention>(
        List<TConvention> conventionsList,
        TConvention newConvention,
        Type existingConventionType)
        => Insert(conventionsList, newConvention, existingConventionType, offset: 0);

    /// <summary>
    ///     Adds a convention after the first convention of the given type, a base type, or a derived type.
    /// </summary>
    /// <typeparam name="TConvention">The type of convention being added.</typeparam>
    /// <param name="conventionsList">The list of existing convention instances to scan.</param>
    /// <param name="newConvention">The new convention.</param>
    /// <param name="existingConventionType">The type of the existing convention.</param>
    /// <returns><see langword="true" /> if the convention was added.</returns>
    public static bool AddAfter<TConvention>(
        List<TConvention> conventionsList,
        TConvention newConvention,
        Type existingConventionType)
        => Insert(conventionsList, newConvention, existingConventionType, offset: 1);

    private static bool Insert<TConvention>(
        List<TConvention> conventionsList,
        TConvention newConvention,
        Type existingConventionType,
        int offset)
    {
        Check.NotNull(conventionsList);
        Check.NotNull(newConvention);
        Check.NotNull(existingConventionType);

        var index = conventionsList.FindIndex(
            c => c?.GetType() is { } registeredType
                && (existingConventionType.IsAssignableFrom(registeredType)
                    || registeredType.IsAssignableFrom(existingConventionType)));
        if (index < 0)
        {
            return false;
        }

        conventionsList.Insert(index + offset, newConvention);
        return true;
    }

    /// <summary>
    ///     Removes registrations of the first convention type derived from the given type,
    ///     or of the given type and its base types if no derived type is registered.
    /// </summary>
    /// <param name="conventionType">The convention type to remove.</param>
    public virtual void Remove(Type conventionType)
        => Replace(Check.NotNull(conventionType), null);

    /// <summary>
    ///     Removes registrations of the first convention type derived from the given type,
    ///     or of the given type and its base types if no derived type is registered in the list.
    /// </summary>
    /// <typeparam name="TConvention">The type of convention being removed.</typeparam>
    /// <param name="conventionsList">The list of existing convention instances to scan.</param>
    /// <param name="existingConventionType">The type of the existing convention.</param>
    /// <returns><see langword="true" /> if the convention was removed.</returns>
    public static bool Remove<TConvention>(
        List<TConvention> conventionsList,
        Type existingConventionType)
    {
        Check.NotNull(conventionsList);
        Check.NotNull(existingConventionType);

        return ReplaceOrRemoveConvention(conventionsList, existingConventionType, null);
    }

    /// <summary>
    ///     <para>
    ///         Call this method to build a <see cref="ConventionSet" /> for only core services when using
    ///         the <see cref="ModelBuilder" /> outside of <see cref="DbContext.OnModelCreating" />.
    ///     </para>
    ///     <para>
    ///         Note that it is unusual to use this method. Consider using <see cref="DbContext" /> in the normal way instead.
    ///     </para>
    /// </summary>
    /// <returns>The convention set.</returns>
    public static ConventionSet CreateConventionSet(DbContext context)
        => context.GetService<IConventionSetBuilder>().CreateConventionSet();
}
