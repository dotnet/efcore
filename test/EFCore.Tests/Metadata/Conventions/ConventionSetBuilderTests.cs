// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

public class ConventionSetBuilderTests
{
    [Fact]
    public void Can_create_a_model_builder_with_given_conventions_only()
    {
        var convention = new TestEntityTypeAddedConvention();
        var conventions = new ConventionSet();
        conventions.EntityTypeAddedConventions.Add(convention);

        var modelBuilder = new ModelBuilder(conventions);

        modelBuilder.Entity<Random>();

        Assert.True(convention.Applied);
        Assert.NotNull(modelBuilder.Model.FindEntityType(typeof(Random)));
    }

    private class TestEntityTypeAddedConvention : IEntityTypeAddedConvention
    {
        public bool Applied { get; private set; }

        public void ProcessEntityTypeAdded(
            IConventionEntityTypeBuilder entityTypeBuilder,
            IConventionContext<IConventionEntityTypeBuilder> context)
            => Applied = true;
    }

    [Fact]
#pragma warning disable xUnit1028 // Test method returns non-void; return value used by overrides
    public virtual IMutableModel Can_build_a_model_with_default_conventions_without_DI()
#pragma warning restore xUnit1028
    {
        var modelBuilder = new ModelBuilder(GetConventionSet());
        modelBuilder.Entity<Product>();

        var model = modelBuilder.Model;
        Assert.NotNull(model.GetEntityTypes().Single());

        return model;
    }

    [Fact]
#pragma warning disable xUnit1028 // Test method returns non-void; return value used by overrides
    public virtual IMutableModel Can_build_a_model_with_default_conventions_without_DI_new()
#pragma warning restore xUnit1028
    {
        var modelBuilder = GetModelBuilder();
        modelBuilder.Entity<Product>();

        var model = modelBuilder.Model;
        Assert.NotNull(model.GetEntityTypes().Single());

        return model;
    }

    [Fact]
    public virtual void Can_add_remove_and_replace_conventions()
    {
        var conventionSet = GetConventionSet();

        Assert.DoesNotContain(conventionSet.ModelFinalizingConventions, c => c is TestConvention);

        conventionSet.Add(new TestConvention());

        Assert.Contains(conventionSet.ModelFinalizingConventions, c => c is TestConvention);
        Assert.DoesNotContain(conventionSet.ModelInitializedConventions, c => c is DerivedTestConvention);

        conventionSet.Replace<TestConvention>(new DerivedTestConvention());

        Assert.Contains(conventionSet.ModelFinalizingConventions, c => c is DerivedTestConvention);
        Assert.Contains(conventionSet.ModelInitializedConventions, c => c is DerivedTestConvention);

        conventionSet.Remove(typeof(TestConvention));

        Assert.DoesNotContain(conventionSet.ModelFinalizingConventions, c => c is TestConvention);
        Assert.DoesNotContain(conventionSet.ModelInitializedConventions, c => c is DerivedTestConvention);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Changes_only_the_first_derived_convention_type_across_event_lists(bool replace)
    {
        var conventionSet = new ConventionSet();
        var baseConvention = new TestConvention();
        var firstDerived = new DerivedTestConvention();
        var secondDerived = new OtherDerivedTestConvention();
        var replacement = new ReplacementTestConvention();

        conventionSet.ModelInitializedConventions.Add(firstDerived);
        conventionSet.ModelFinalizingConventions.AddRange([baseConvention, secondDerived, firstDerived, new DerivedTestConvention()]);

        if (replace)
        {
            conventionSet.Replace<TestConvention>(replacement);

            Assert.Equal<IModelFinalizingConvention>(
                [baseConvention, secondDerived, replacement, replacement], conventionSet.ModelFinalizingConventions);
            Assert.Same(replacement, Assert.Single(conventionSet.ModelFinalizedConventions));
        }
        else
        {
            conventionSet.Remove(typeof(TestConvention));

            Assert.Equal<IModelFinalizingConvention>([baseConvention, secondDerived], conventionSet.ModelFinalizingConventions);
        }

        Assert.Empty(conventionSet.ModelInitializedConventions);
    }

    [Fact]
    public void List_helpers_prefer_the_first_derived_type_then_match_base_types()
    {
        var baseConvention = new TestConvention();
        var firstDerived = new DerivedTestConvention();
        var secondDerived = new OtherDerivedTestConvention();
        var replacement = new TestConvention();
        var conventions = new List<IModelFinalizingConvention> { baseConvention, firstDerived, secondDerived };

        Assert.True(ConventionSet.Replace(conventions, replacement));
        Assert.Equal<IModelFinalizingConvention>([baseConvention, replacement, secondDerived], conventions);

        Assert.True(ConventionSet.Remove(conventions, typeof(DerivedTestConvention)));
        Assert.Same(secondDerived, Assert.Single(conventions));
        Assert.False(ConventionSet.Replace(conventions, new DerivedTestConvention()));
        Assert.False(ConventionSet.Remove(conventions, typeof(DerivedTestConvention)));
        Assert.Same(secondDerived, Assert.Single(conventions));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Adds_relative_to_the_first_related_convention(bool before)
    {
        var baseConvention = new TestConvention();
        var derivedConvention = new DerivedTestConvention();
        var newConvention = new OtherDerivedTestConvention();
        var conventions = new List<IModelFinalizingConvention> { baseConvention, derivedConvention };

        Assert.True(Add(typeof(DerivedTestConvention)));
        Assert.Equal<IModelFinalizingConvention>(
            before ? [newConvention, baseConvention, derivedConvention] : [baseConvention, newConvention, derivedConvention],
            conventions);

        conventions.Clear();
        conventions.Add(derivedConvention);
        Assert.True(Add(typeof(TestConvention)));
        Assert.Equal<IModelFinalizingConvention>(
            before ? [newConvention, derivedConvention] : [derivedConvention, newConvention], conventions);

        Assert.False(Add(typeof(ReplacementTestConvention)));
        Assert.Equal<IModelFinalizingConvention>(
            before ? [newConvention, derivedConvention] : [derivedConvention, newConvention], conventions);

        bool Add(Type anchorType)
            => before
                ? ConventionSet.AddBefore(conventions, newConvention, anchorType)
                : ConventionSet.AddAfter(conventions, newConvention, anchorType);
    }

    protected class TestConvention : IModelFinalizingConvention
    {
        public void ProcessModelFinalizing(
            IConventionModelBuilder modelBuilder,
            IConventionContext<IConventionModelBuilder> context)
        {
        }
    }

    protected class DerivedTestConvention : TestConvention, IModelInitializedConvention
    {
        public void ProcessModelInitialized(
            IConventionModelBuilder modelBuilder,
            IConventionContext<IConventionModelBuilder> context)
        {
        }
    }

    private sealed class OtherDerivedTestConvention : TestConvention;

    private sealed class ReplacementTestConvention : TestConvention, IModelFinalizedConvention
    {
        public IModel ProcessModelFinalized(IModel model)
            => model;
    }

    protected virtual ConventionSet GetConventionSet()
        => InMemoryConventionSetBuilder.Build();

    protected virtual ModelBuilder GetModelBuilder()
        => InMemoryConventionSetBuilder.CreateModelBuilder();

    [Table("ProductTable")]
    protected class Product
    {
        public virtual int Id { get; set; }
        public virtual string Name { get; set; } = null!;
    }
}
