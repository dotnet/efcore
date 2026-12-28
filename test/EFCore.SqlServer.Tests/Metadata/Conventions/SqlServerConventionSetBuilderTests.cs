// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

public class SqlServerConventionSetBuilderTests : ConventionSetBuilderTests
{
    [Fact]
    public void Removing_base_type_and_switching_key_does_not_copy_convention_identity_to_complex_property()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        var baseBuilder = modelBuilder.Entity<ComplexKeyBase>();
        baseBuilder.ComplexProperty(e => e.Key);
        baseBuilder.HasKey("Key.Value");
        var derivedBuilder = modelBuilder.Entity<ComplexKeyDerived>();

        derivedBuilder.HasBaseType((Type?)null);
        derivedBuilder.HasKey(e => e.Id);

        var model = modelBuilder.FinalizeModel();
        var baseType = model.FindEntityType(typeof(ComplexKeyBase))!;
        var derivedType = model.FindEntityType(typeof(ComplexKeyDerived))!;
        var baseProperty = baseType.FindComplexProperty(nameof(ComplexKeyBase.Key))!.ComplexType.FindProperty(nameof(ComplexKey.Value))!;
        var derivedProperty = derivedType.FindComplexProperty(nameof(ComplexKeyBase.Key))!.ComplexType.FindProperty(nameof(ComplexKey.Value))!;
        Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, baseProperty.GetValueGenerationStrategy());
        Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, derivedType.FindProperty(nameof(ComplexKeyBase.Id))!.GetValueGenerationStrategy());
        Assert.Equal(ValueGenerated.Never, derivedProperty.ValueGenerated);
        Assert.Equal(SqlServerValueGenerationStrategy.None, derivedProperty.GetValueGenerationStrategy());
    }

    private class ComplexKeyBase
    {
        public int Id { get; set; }
        public ComplexKey Key { get; set; } = null!;
    }

    private class ComplexKeyDerived : ComplexKeyBase;

    private class ComplexKey
    {
        public int Value { get; set; }
    }

#pragma warning disable xUnit1028
    public override IMutableModel Can_build_a_model_with_default_conventions_without_DI()
#pragma warning restore xUnit1028
    {
        var model = base.Can_build_a_model_with_default_conventions_without_DI();

        Assert.Equal("ProductTable", model.GetEntityTypes().Single().GetTableName());

        return model;
    }

    protected override ConventionSet GetConventionSet()
        => SqlServerConventionSetBuilder.Build();

    protected override ModelBuilder GetModelBuilder()
        => SqlServerConventionSetBuilder.CreateModelBuilder();
}
