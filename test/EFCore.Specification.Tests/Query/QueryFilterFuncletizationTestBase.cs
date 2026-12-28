// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable AccessToDisposedClosure
// ReSharper disable PossibleNullReferenceException
// ReSharper disable InconsistentNaming

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class QueryFilterFuncletizationTestBase<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : QueryFilterFuncletizationFixtureBase, new()
{
    protected TFixture Fixture { get; } = fixture;

    protected QueryFilterFuncletizationContext CreateContext()
        => Fixture.CreateContext();

    [Fact]
    public virtual void DbContext_property_parameter_does_not_clash_with_closure_parameter_name()
    {
        using var context = CreateContext();
        var Field = false;
        Assert.Single(context.Set<FieldFilter>().Where(e => e.IsEnabled == Field).ToList());
    }

    [Fact]
    public virtual void DbContext_property_parameter_does_not_clash_with_closure_parameter_of_same_name()
    {
        using var context = CreateContext();

        // Named like the filter's parameter for context.Field (false), and like the next name for it, with a different value
        var ef_filter__Field = true;
        var ef_filter__Field0 = true;
        var query = context.Set<FieldFilter>().Where(e => e.IsEnabled != ef_filter__Field && e.IsEnabled != ef_filter__Field0);

        Assert.False(Assert.Single(query.ToList()).IsEnabled);

        // Again from the query cache, with the opposite values
        context.Field = true;
        ef_filter__Field = false;
        ef_filter__Field0 = false;

        Assert.True(Assert.Single(query.ToList()).IsEnabled);
    }

    [Fact]
    public virtual void DbContext_field_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<FieldFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Field = true;

        entity = Assert.Single(context.Set<FieldFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void DbContext_property_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<PropertyFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Property = true;

        entity = Assert.Single(context.Set<PropertyFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void DbContext_method_call_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<MethodCallFilter>().ToList());
        Assert.Equal(2, entity.Tenant);
    }

    [Fact]
    public virtual void DbContext_list_is_parameterized()
    {
        using var context = CreateContext();
        // Default value of TenantIds is null
        var query = context.Set<ListFilter>().ToList();
        Assert.Empty(query);

        context.TenantIds = [];
        query = context.Set<ListFilter>().ToList();
        Assert.Empty(query);

        context.TenantIds = [1];
        query = context.Set<ListFilter>().ToList();
        Assert.Single(query);

        context.TenantIds = [2, 3];
        query = context.Set<ListFilter>().ToList();
        Assert.Equal(2, query.Count);
    }

    [Fact]
    public virtual void DbContext_property_chain_is_parameterized()
    {
        using var context = CreateContext();
        // This throws because IndirectionFlag is null
        Assert.Throws<NullReferenceException>(() => context.Set<PropertyChainFilter>().ToList());

        context.IndirectionFlag = new Indirection { Enabled = false };
        var entity = Assert.Single(context.Set<PropertyChainFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.IndirectionFlag = new Indirection { Enabled = true };
        entity = Assert.Single(context.Set<PropertyChainFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void DbContext_property_method_call_is_parameterized()
    {
        using var context = CreateContext();
        // This throws because IndirectionFlag is null
        Assert.Throws<NullReferenceException>(() => context.Set<PropertyMethodCallFilter>().ToList());

        context.IndirectionFlag = new Indirection();
        var entity = Assert.Single(context.Set<PropertyMethodCallFilter>().ToList());
        Assert.Equal(2, entity.Tenant);
    }

    [Fact]
    public virtual void DbContext_method_call_chain_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<MethodCallChainFilter>().ToList());
        Assert.Equal(2, entity.Tenant);
    }

    [Fact]
    public virtual void DbContext_complex_expression_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<ComplexFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Property = true;

        entity = Assert.Single(context.Set<ComplexFilter>().ToList());
        Assert.True(entity.IsEnabled);

        context.Tenant = -3;
        Assert.Empty(context.Set<ComplexFilter>().ToList());
    }

    [Fact]
    public virtual void DbContext_property_based_filter_does_not_short_circuit()
    {
        using var context = CreateContext();
        context.IsModerated = true;
        Assert.Single(context.Set<ShortCircuitFilter>().ToList());

        context.IsModerated = false;
        Assert.Single(context.Set<ShortCircuitFilter>().ToList());

        context.IsModerated = null;
        var query = context.Set<ShortCircuitFilter>().ToList();
        Assert.Equal(2, query.Count);
    }

    [Fact]
    public virtual void DbContext_property_coalesce_with_nullable_value_type_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<CoalesceValueFilter>().ToList());
        Assert.Equal(1, entity.Tenant);

        context.NullableTenant = 2;
        entity = Assert.Single(context.Set<CoalesceValueFilter>().ToList());
        Assert.Equal(2, entity.Tenant);

        context.NullableTenant = null;
        entity = Assert.Single(context.Set<CoalesceValueFilter>().ToList());
        Assert.Equal(1, entity.Tenant);
    }

    [Fact]
    public virtual void DbContext_property_coalesce_with_nullable_reference_type_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<CoalesceReferenceFilter>().ToList());
        Assert.Equal("A", entity.Code);

        context.NullableCode = "B";
        entity = Assert.Single(context.Set<CoalesceReferenceFilter>().ToList());
        Assert.Equal("B", entity.Code);

        context.NullableCode = null;
        entity = Assert.Single(context.Set<CoalesceReferenceFilter>().ToList());
        Assert.Equal("A", entity.Code);
    }

    [Fact]
    public virtual void DbContext_property_coalesce_in_named_filter_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<CoalesceNamedFilter>().ToList());
        Assert.Equal(1, entity.Tenant);

        context.NullableTenant = 2;
        entity = Assert.Single(context.Set<CoalesceNamedFilter>().ToList());
        Assert.Equal(2, entity.Tenant);

        context.NullableTenant = null;
        entity = Assert.Single(context.Set<CoalesceNamedFilter>().ToList());
        Assert.Equal(1, entity.Tenant);
    }

    [Fact]
    public virtual void DbContext_property_coalesce_in_compiled_query_is_parameterized()
    {
        using var context = CreateContext();
        var query = EF.CompileQuery((QueryFilterFuncletizationContext c) => c.Set<CoalesceValueFilter>());

        var entity = Assert.Single(query(context).ToList());
        Assert.Equal(1, entity.Tenant);

        context.NullableTenant = 2;
        entity = Assert.Single(query(context).ToList());
        Assert.Equal(2, entity.Tenant);

        context.NullableTenant = null;
        entity = Assert.Single(query(context).ToList());
        Assert.Equal(1, entity.Tenant);
    }

    [Fact]
    public virtual void DbContext_property_coalesce_with_column_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<CoalesceColumnFilter>().ToList());
        Assert.Equal(1, entity.Tenant);

        context.NullableTenant = 2;
        entity = Assert.Single(context.Set<CoalesceColumnFilter>().ToList());
        Assert.Equal(2, entity.Tenant);

        context.NullableTenant = null;
        entity = Assert.Single(context.Set<CoalesceColumnFilter>().ToList());
        Assert.Equal(1, entity.Tenant);
    }

    [Fact]
    public virtual void EntityTypeConfiguration_DbContext_field_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<EntityTypeConfigurationFieldFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Field = true;

        entity = Assert.Single(context.Set<EntityTypeConfigurationFieldFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void EntityTypeConfiguration_DbContext_property_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<EntityTypeConfigurationPropertyFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Property = true;

        entity = Assert.Single(context.Set<EntityTypeConfigurationPropertyFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void EntityTypeConfiguration_DbContext_method_call_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<EntityTypeConfigurationMethodCallFilter>().ToList());
        Assert.Equal(2, entity.Tenant);
    }

    [Fact]
    public virtual void EntityTypeConfiguration_DbContext_property_chain_is_parameterized()
    {
        using var context = CreateContext();
        // This throws because IndirectionFlag is null
        Assert.Throws<NullReferenceException>(() => context.Set<EntityTypeConfigurationPropertyChainFilter>().ToList());

        context.IndirectionFlag = new Indirection { Enabled = false };
        var entity = Assert.Single(context.Set<EntityTypeConfigurationPropertyChainFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.IndirectionFlag = new Indirection { Enabled = true };
        entity = Assert.Single(context.Set<EntityTypeConfigurationPropertyChainFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void Local_method_DbContext_field_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<LocalMethodFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Field = true;

        entity = Assert.Single(context.Set<LocalMethodFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void Local_static_method_DbContext_property_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<LocalMethodParamsFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Property = true;

        entity = Assert.Single(context.Set<LocalMethodParamsFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void Remote_method_DbContext_property_method_call_is_parameterized()
    {
        using var context = CreateContext();
        // This throws because IndirectionFlag is null
        Assert.Throws<NullReferenceException>(() => context.Set<RemoteMethodParamsFilter>().ToList());

        context.IndirectionFlag = new Indirection();
        var entity = Assert.Single(context.Set<RemoteMethodParamsFilter>().ToList());
        Assert.Equal(2, entity.Tenant);
    }

    [Fact]
    public virtual void Extension_method_DbContext_field_is_parameterized()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Set<ExtensionBuilderFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.Field = true;

        entity = Assert.Single(context.Set<ExtensionBuilderFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void Extension_method_DbContext_property_chain_is_parameterized()
    {
        using var context = CreateContext();
        // This throws because IndirectionFlag is null
        Assert.Throws<NullReferenceException>(() => context.Set<ExtensionContextFilter>().ToList());

        context.IndirectionFlag = new Indirection { Enabled = false };
        var entity = Assert.Single(context.Set<ExtensionContextFilter>().ToList());
        Assert.False(entity.IsEnabled);

        context.IndirectionFlag = new Indirection { Enabled = true };
        entity = Assert.Single(context.Set<ExtensionContextFilter>().ToList());
        Assert.True(entity.IsEnabled);
    }

    [Fact]
    public virtual void Using_DbSet_in_filter_works()
    {
        using var context = CreateContext();
        Assert.Single(context.Set<PrincipalSetFilter>().ToList());
    }

    [Fact]
    public virtual void Using_Context_set_method_in_filter_works()
    {
        using var context = CreateContext();
        var query = context.Dependents.ToList();

        Assert.Equal(2, query.Count);
    }

    [Fact]
    public virtual void Static_member_from_dbContext_is_inlined()
    {
        using var context = CreateContext();
        var query = context.Set<DbContextStaticMemberFilter>().ToList();

        Assert.Equal(2, query.Count);
    }

    [Fact]
    public virtual void Static_member_from_non_dbContext_is_inlined()
    {
        using var context = CreateContext();
        var query = context.Set<StaticMemberFilter>().ToList();

        var entity = Assert.Single(query);
    }

    [Fact]
    public virtual void Local_variable_from_OnModelCreating_is_inlined()
    {
        using var context = CreateContext();
        var query = context.Set<LocalVariableFilter>().ToList();

        var entity = Assert.Single(query);
    }

    [Fact]
    public virtual void Local_variable_from_OnModelCreating_can_throw_exception()
    {
        using var context = CreateContext();
        Assert.Equal(
            CoreStrings.ExpressionParameterizationExceptionSensitive(
                "value(Microsoft.EntityFrameworkCore.Query.QueryFilterFuncletizationContext+<>c__DisplayClass37_0).flag.Enabled"),
            Assert.Throws<InvalidOperationException>(() => context.Set<LocalVariableErrorFilter>().ToList()).Message);
    }

    [Fact]
    public virtual void Method_parameter_is_inlined()
    {
        using var context = CreateContext();
        Assert.Empty(context.Set<ParameterFilter>().ToList());
    }

    [Fact]
    public virtual void Using_multiple_context_in_filter_parametrize_only_current_context()
    {
        using var context = CreateContext();
        var query = context.Set<MultiContextFilter>().ToList();
        Assert.Single(query);

        context.Property = true;

        query = context.Set<MultiContextFilter>().ToList();
        Assert.Equal(2, query.Count);
    }

    [Fact]
    public virtual void Using_multiple_entities_with_filters_reuses_parameters()
    {
        using var context = CreateContext();
        context.Tenant = 1;
        context.Property = false;

        var query = context.Set<DeDupeFilter1>()
            .Include(x => x.DeDupeFilter2s)
            .Include(x => x.DeDupeFilter3s)
            .ToList();

        Assert.Single(query);
        Assert.Single(query[0].DeDupeFilter2s);
        Assert.Single(query[0].DeDupeFilter3s);
    }
}
