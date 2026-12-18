// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore;

public class ApiConsistencyTest(ApiConsistencyTest.ApiConsistencyFixture fixture)
    : ApiConsistencyTestBase<ApiConsistencyTest.ApiConsistencyFixture>(fixture)
{
    protected override Assembly TargetAssembly
        => typeof(EntityType).Assembly;

    protected override void AddServices(ServiceCollection serviceCollection)
        => new EntityFrameworkServicesBuilder(serviceCollection).TryAddCoreServices();

    public class ApiConsistencyFixture : ApiConsistencyFixtureBase
    {
        protected override void Initialize()
        {
            AddInstanceMethods(
                MetadataTypes.ToDictionary(
                    type => type.Key,
                    type => (type.Value.Mutable, type.Value.Convention, type.Value.ConventionBuilder!, type.Value.Runtime!)));

            MirrorTypes.Add(typeof(PropertyBuilder), typeof(ComplexTypePropertyBuilder));

            base.Initialize();
        }

        public override HashSet<Type> FluentApiTypes { get; } =
        [
            typeof(ModelBuilder),
            typeof(CollectionCollectionBuilder),
            typeof(CollectionCollectionBuilder<,>),
            typeof(CollectionNavigationBuilder),
            typeof(CollectionNavigationBuilder<,>),
            typeof(DataBuilder),
            typeof(DataBuilder<>),
            typeof(DiscriminatorBuilder),
            typeof(DiscriminatorBuilder<>),
            typeof(EntityTypeBuilder),
            typeof(EntityTypeBuilder<>),
            typeof(ElementTypeBuilder),
            typeof(ComplexPropertyBuilder),
            typeof(ComplexPropertyBuilder<>),
            typeof(ComplexTypePrimitiveCollectionBuilder),
            typeof(ComplexTypePrimitiveCollectionBuilder<>),
            typeof(ComplexCollectionBuilder),
            typeof(ComplexCollectionBuilder<>),
            typeof(IndexBuilder),
            typeof(IndexBuilder<>),
            typeof(TriggerBuilder),
            typeof(InvertibleRelationshipBuilderBase),
            typeof(KeyBuilder),
            typeof(KeyBuilder<>),
            typeof(NavigationBuilder),
            typeof(NavigationBuilder<,>),
            typeof(OwnedNavigationBuilder),
            typeof(OwnedNavigationBuilder<,>),
            typeof(OwnedEntityTypeBuilder),
            typeof(OwnedEntityTypeBuilder<>),
            typeof(OwnershipBuilder),
            typeof(OwnershipBuilder<,>),
            typeof(PropertyBuilder),
            typeof(PropertyBuilder<>),
            typeof(PrimitiveCollectionBuilder),
            typeof(PrimitiveCollectionBuilder<>),
            typeof(ComplexTypePropertyBuilder),
            typeof(ComplexTypePropertyBuilder<>),
            typeof(ReferenceCollectionBuilder),
            typeof(ReferenceCollectionBuilder<,>),
            typeof(ReferenceNavigationBuilder),
            typeof(ReferenceNavigationBuilder<,>),
            typeof(ReferenceReferenceBuilder),
            typeof(ReferenceReferenceBuilder<,>),
            typeof(RelationshipBuilderBase),
            typeof(DbContextOptionsBuilder),
            typeof(DbContextOptionsBuilder<>),
            typeof(EntityFrameworkServiceCollectionExtensions)
        ];

        public override HashSet<MethodInfo> VirtualMethodExceptions { get; } = MethodSet(
            typeof(CompiledQueryCacheKeyGenerator).GetMethod("GenerateCacheKeyCore", AnyInstance),
            typeof(InternalEntityEntry).GetMethod("get_Item"),
            typeof(InternalEntityEntry).GetMethod("set_Item"),
            typeof(InternalEntityEntry).GetMethod(nameof(InternalEntityEntry.HasExplicitValue)),
            typeof(DiagnosticsLogger<>).GetMethod("DispatchEventData", AnyInstance),
            typeof(DiagnosticsLogger<>).GetMethod("ShouldLog", AnyInstance),
            typeof(DiagnosticsLogger<>).GetMethod("NeedsEventData", AnyInstance),
            typeof(ChangeDetector).GetMethod("DetectValueChange"),
            typeof(ChangeDetector).GetMethod("DetectNavigationChange"),
            typeof(StateManager).GetMethod("get_ChangeDetector"),
            typeof(JsonValueReaderWriter<>).GetMethod(
                nameof(JsonValueReaderWriter.FromJson), [typeof(Utf8JsonReaderManager).MakeByRefType(), typeof(object)]),
            typeof(JsonValueReaderWriter<>).GetMethod(
                nameof(JsonValueReaderWriter.FromJson),
                [typeof(Utf8JsonReaderManager).MakeByRefType(), typeof(DbContext), typeof(object)]),
            typeof(JsonValueReaderWriter<>).GetMethod(
                nameof(JsonValueReaderWriter.ToJson), [typeof(Utf8JsonWriter), typeof(object)]),
            typeof(JsonValueReaderWriter<>).GetMethod(
                nameof(JsonValueReaderWriter.ToJson), [typeof(Utf8JsonWriter), typeof(object), typeof(DbContext)]),
            typeof(JsonValueReaderWriter<>).GetMethod("get_ValueType"),
            typeof(JsonValueReaderWriter).GetMethod(nameof(JsonValueReaderWriter.FromJsonString), [typeof(string), typeof(object)]),
            typeof(JsonValueReaderWriter).GetMethod(
                nameof(JsonValueReaderWriter.FromJsonString), [typeof(string), typeof(DbContext), typeof(object)]),
            typeof(JsonValueReaderWriter).GetMethod(
                nameof(JsonValueReaderWriter.FromJsonString), [typeof(string), typeof(DbContext), typeof(object), typeof(JsonReaderOptions)]),
            typeof(JsonValueReaderWriter).GetMethod(nameof(JsonValueReaderWriter.ToJsonString), [typeof(object)]),
            typeof(JsonValueReaderWriter).GetMethod(nameof(JsonValueReaderWriter.ToJsonString), [typeof(object), typeof(DbContext)]),
            typeof(JsonValueReaderWriter).GetMethod(
                nameof(JsonValueReaderWriter.ToJsonString), [typeof(object), typeof(DbContext), typeof(JsonWriterOptions)]));

        public override HashSet<MethodInfo> NotAnnotatedMethods { get; } = MethodSet(
            typeof(DbContext).GetMethod(nameof(DbContext.OnConfiguring), AnyInstance),
            typeof(DbContext).GetMethod(nameof(DbContext.OnModelCreating), AnyInstance),
            typeof(IEntityTypeConfiguration<>).GetMethod(nameof(IEntityTypeConfiguration<Type>.Configure)));

        public override Dictionary<MethodInfo, string> MetadataMethodNameTransformers { get; } = new()
        {
            {
                typeof(IConventionNavigationBuilder).GetMethod(
                    nameof(IConventionNavigationBuilder.EnableLazyLoading), [typeof(bool?), typeof(bool)])!,
                "LazyLoadingEnabled"
            },
            {
                typeof(IConventionSkipNavigationBuilder).GetMethod(
                    nameof(IConventionSkipNavigationBuilder.EnableLazyLoading), [typeof(bool?), typeof(bool)])!,
                "LazyLoadingEnabled"
            }
        };

        public override HashSet<MethodInfo> UnmatchedMetadataMethods { get; } = MethodSet(
            typeof(PropertyBuilder).GetMethod(
                nameof(PropertyBuilder.HasValueGenerator), 0, [typeof(Func<IProperty, ITypeBase, ValueGenerator>)]),
            typeof(ComplexPropertyBuilder).GetMethod(
                nameof(ComplexPropertyBuilder.ComplexProperty), 0, [typeof(string)]),
            typeof(ComplexPropertyBuilder).GetMethod(
                nameof(ComplexPropertyBuilder.ComplexProperty), 0, [typeof(Type), typeof(string)]),
            typeof(ComplexPropertyBuilder).GetMethod(
                nameof(ComplexPropertyBuilder.ComplexProperty), 0, [typeof(Type), typeof(string), typeof(string)]),
            typeof(ComplexCollectionBuilder).GetMethod(
                nameof(ComplexCollectionBuilder.ComplexCollection), 0, [typeof(string)]),
            typeof(ComplexCollectionBuilder).GetMethod(
                nameof(ComplexCollectionBuilder.ComplexCollection), 0, [typeof(Type), typeof(string)]),
            typeof(ComplexCollectionBuilder).GetMethod(
                nameof(ComplexCollectionBuilder.ComplexCollection), 0, [typeof(Type), typeof(string), typeof(string)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsOne), 0, [typeof(string), typeof(string)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsOne), 0, [typeof(string), typeof(Type), typeof(string)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsOne), 0, [typeof(Type), typeof(string)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsMany), 0, [typeof(string), typeof(string)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsMany), 0, [typeof(string), typeof(Type), typeof(string)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsMany), 0, [typeof(Type), typeof(string)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsOne), 0,
                [typeof(string), typeof(string), typeof(Action<OwnedNavigationBuilder>)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsOne), 0,
                [typeof(string), typeof(Type), typeof(string), typeof(Action<OwnedNavigationBuilder>)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsOne), 0, [typeof(Type), typeof(string), typeof(Action<OwnedNavigationBuilder>)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsMany), 0,
                [typeof(string), typeof(string), typeof(Action<OwnedNavigationBuilder>)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsMany), 0,
                [typeof(string), typeof(Type), typeof(string), typeof(Action<OwnedNavigationBuilder>)]),
            typeof(OwnedNavigationBuilder).GetMethod(
                nameof(OwnedNavigationBuilder.OwnsMany), 0, [typeof(Type), typeof(string), typeof(Action<OwnedNavigationBuilder>)]),
            typeof(IConventionPropertyBase).GetMethod(nameof(IConventionPropertyBase.SetField), [typeof(string), typeof(bool)]),
            typeof(IReadOnlyAnnotatable).GetMethod(nameof(IReadOnlyAnnotatable.FindAnnotation)),
            typeof(IReadOnlyAnnotatable).GetMethod(nameof(IReadOnlyAnnotatable.GetAnnotations)),
            typeof(IReadOnlyAnnotatable).GetMethod(nameof(IReadOnlyAnnotatable.GetAnnotation)),
            typeof(IMutableAnnotatable).GetMethod("set_Item"),
            typeof(IConventionAnnotatable).GetMethod(nameof(IConventionAnnotatable.SetAnnotation)),
            typeof(IConventionAnnotatable).GetMethod(nameof(IConventionAnnotatable.SetOrRemoveAnnotation)),
            typeof(IConventionModelBuilder).GetMethod(nameof(IConventionModelBuilder.HasNoEntityType)),
            typeof(IConventionModelBuilder).GetMethod(nameof(IConventionModelBuilder.ComplexType)),
            typeof(IReadOnlyEntityType).GetMethod(nameof(IReadOnlyEntityType.GetConcreteDerivedTypesInclusive)),
            typeof(IMutableEntityType).GetMethod(nameof(IMutableEntityType.AddData)),
            typeof(IConventionEntityType).GetMethod(nameof(IConventionEntityType.SetBaseType)),
            typeof(IReadOnlyNavigationBase).GetMethod("get_DeclaringEntityType"),
            typeof(IReadOnlyNavigationBase).GetMethod("get_TargetEntityType"),
            typeof(IReadOnlyNavigationBase).GetMethod("get_Inverse"),
            typeof(IConventionAnnotatableBuilder).GetMethod(nameof(IConventionAnnotatableBuilder.HasNonNullAnnotation)),
            typeof(IConventionEntityTypeBuilder).GetMethod(nameof(IConventionEntityTypeBuilder.RemoveUnusedImplicitProperties)),
            typeof(IConventionTypeBaseBuilder).GetMethod(nameof(IConventionTypeBaseBuilder.RemoveUnusedImplicitProperties)),
            typeof(IConventionEntityTypeBuilder).GetMethod(nameof(IConventionEntityTypeBuilder.GetTargetEntityTypeBuilder)));

        public override HashSet<MethodInfo> MetadataMethodExceptions { get; } = MethodSet(
            typeof(IConventionAnnotatable).GetMethod(nameof(IConventionAnnotatable.SetAnnotation)),
            typeof(IConventionAnnotatable).GetMethod(nameof(IConventionAnnotatable.SetOrRemoveAnnotation)),
            typeof(IConventionAnnotatable).GetMethod(nameof(IConventionAnnotatable.AddAnnotations)),
            typeof(IMutableAnnotatable).GetMethod(nameof(IMutableAnnotatable.AddAnnotations)),
            typeof(IConventionModel).GetMethod(nameof(IConventionModel.IsIgnoredType)),
            typeof(IConventionModel).GetMethod(nameof(IConventionModel.AddOwned)),
            typeof(IConventionModel).GetMethod(nameof(IConventionModel.AddShared)),
            typeof(IMutableModel).GetMethod(nameof(IMutableModel.AddOwned)),
            typeof(IMutableModel).GetMethod(nameof(IMutableModel.AddShared)),
            typeof(IMutableEntityType).GetMethod(nameof(IMutableEntityType.AddData)),
            typeof(IConventionEntityType).GetMethod(nameof(IConventionEntityType.LeastDerivedType)),
            typeof(IConventionEntityType).GetMethod(
                nameof(IConventionEntityType.SetQueryFilter), [typeof(string), typeof(LambdaExpression), typeof(bool)])
        );

        private static HashSet<MethodInfo> MethodSet(params MethodInfo?[] methods)
            => [.. methods.Select(method => method!)];
    }
}
