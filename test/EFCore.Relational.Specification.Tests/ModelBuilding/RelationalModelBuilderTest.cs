// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Text.Json.Serialization;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.ModelBuilding;

public class RelationalModelBuilderTest : ModelBuilderTest
{
    public abstract class RelationalNonRelationshipTestBase(RelationalModelBuilderFixture fixture) : NonRelationshipTestBase(fixture)
    {
        [Fact]
        public virtual void Can_use_table_splitting()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.HasDefaultSchema("dbo");

            modelBuilder.Entity<Order>().SplitToTable(
                "OrderDetails", s =>
                {
                    s.ExcludeFromMigrations();
                    var propertyBuilder = s.Property(o => o.CustomerId);
                    var columnBuilder = propertyBuilder.HasColumnName("id");
                    if (columnBuilder is IInfrastructure<ColumnBuilder<int?>> genericBuilder)
                    {
                        Assert.IsType<PropertyBuilder<int?>>(genericBuilder.Instance.GetInfrastructure<PropertyBuilder<int?>>());
                        Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(genericBuilder.GetInfrastructure().Overrides);
                    }
                    else
                    {
                        var nonGenericBuilder = (IInfrastructure<ColumnBuilder>)columnBuilder;
                        Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                        Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(nonGenericBuilder.Instance.Overrides);
                    }
                });
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.False(entity.IsTableExcludedFromMigrations());
            Assert.False(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.True(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("OrderDetails", "dbo")));
            Assert.Same(
                entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails", "dbo")));

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.Table("OrderDetails", "dbo")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.Table("OrderDetails", "dbo")));
        }

        [Fact]
        public virtual void Can_use_table_splitting_with_schema()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<Order>().ToTable("Order", "dbo")
                .SplitToTable(
                    "OrderDetails", "sch", s =>
                        s.ExcludeFromMigrations()
                            .Property(o => o.CustomerId).HasColumnName("id"));
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.False(entity.IsTableExcludedFromMigrations());
            Assert.False(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.True(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Same(
                entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(Order), "Order"),
                Assert.Throws<InvalidOperationException>(() => entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("Order")))
                    .Message);

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.Table("Order")));
        }

        [Fact]
        public virtual void Can_use_optional_table_splitting()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.HasDefaultSchema("dbo");

            modelBuilder.Entity<Order>().SplitToTable(
                "OrderDetails", s =>
                {
                    s.IsOptional();
                    s.Property(o => o.CustomerId);
                });
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;
            var fragment = entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails", "dbo"))!;

            Assert.True(fragment.IsOptional);
        }

        [Fact]
        public virtual void Can_revert_optional_table_splitting()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.HasDefaultSchema("dbo");

            modelBuilder.Entity<Order>().SplitToTable(
                "OrderDetails", s =>
                {
                    s.IsOptional();
                    s.IsOptional(false);
                    s.Property(o => o.CustomerId);
                });
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;
            var fragment = entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails", "dbo"))!;

            Assert.False(fragment.IsOptional);
        }

        [Fact]
        public virtual void Table_splitting_fragment_is_not_optional_by_default()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.HasDefaultSchema("dbo");

            modelBuilder.Entity<Order>().SplitToTable(
                "OrderDetails", s => s.Property(o => o.CustomerId));
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;
            var fragment = entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails", "dbo"))!;

            Assert.False(fragment.IsOptional);
        }

        [Fact]
        public virtual void Can_use_view_splitting()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<Order>().ToView("Order")
                .SplitToView(
                    "OrderDetails", s =>
                    {
                        var propertyBuilder = s.Property(o => o.CustomerId);
                        var columnBuilder = propertyBuilder.HasColumnName("id");
                        if (columnBuilder is IInfrastructure<ViewColumnBuilder<int?>> genericBuilder)
                        {
                            Assert.IsType<PropertyBuilder<int?>>(genericBuilder.Instance.GetInfrastructure<PropertyBuilder<int?>>());
                            Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(genericBuilder.GetInfrastructure().Overrides);
                        }
                        else
                        {
                            var nonGenericBuilder = (IInfrastructure<ViewColumnBuilder>)columnBuilder;
                            Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                            Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(nonGenericBuilder.Instance.Overrides);
                        }
                    });
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.Same(entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.View("OrderDetails")));

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.View("Order")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.View("OrderDetails")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.View("OrderDetails")));
        }

        [Fact]
        public virtual void Can_use_view_splitting_with_schema()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<Order>().ToView("Order", "dbo")
                .SplitToView(
                    "OrderDetails", "sch", s =>
                        s.Property(o => o.CustomerId).HasColumnName("id"));
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.Same(
                entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.View("OrderDetails", "sch")));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(Order), "Order"),
                Assert.Throws<InvalidOperationException>(() => entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.View("Order")))
                    .Message);

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.View("Order", "dbo")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.View("OrderDetails", "sch")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.View("OrderDetails", "sch")));
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.View("Order")));
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_return_and_parameter_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureRowsAffectedReturnConflictingParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedParameter()
                            .HasRowsAffectedReturnValue()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_return_and_result_column_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureRowsAffectedReturnConflictingParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedResultColumn()
                            .HasRowsAffectedReturnValue()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_parameter_and_return_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedReturnValue()
                            .HasRowsAffectedParameter()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_result_column_and_return_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedResultColumn("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedReturnValue()
                            .HasRowsAffectedResultColumn()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_result_column_and_parameter_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedResultColumn("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedParameter()
                            .HasRowsAffectedResultColumn()))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_rows_affected_result_column_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .UpdateUsingStoredProcedure(s => s.HasRowsAffectedResultColumn()).Metadata.GetUpdateStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedResultColumn("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(sproc.AddRowsAffectedResultColumn)
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_parameter_and_result_column_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedResultColumn()
                            .HasRowsAffectedParameter()))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_rows_affected_parameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .UpdateUsingStoredProcedure(s => s.HasRowsAffectedParameter()).Metadata.GetUpdateStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(sproc.AddRowsAffectedParameter)
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_parameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasParameter(b => b.Id)).Metadata.GetInsertStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateParameter("Id", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => sproc.AddParameter("Id"))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_original_value_parameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id)).Metadata.GetInsertStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateOriginalValueParameter("Id", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => sproc.AddOriginalValueParameter("Id"))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_result_column_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasResultColumn(b => b.Id)).Metadata.GetInsertStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateResultColumn("Id", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => sproc.AddResultColumn("Id"))
                    .Message);
        }

        [Fact]
        public virtual void Configuring_direction_on_RowsAffectedParameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var param = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasRowsAffectedParameter()).Metadata.GetInsertStoredProcedure()!.Parameters.Single();

            Assert.Equal(
                RelationalStrings.StoredProcedureParameterInvalidConfiguration("Direction", "RowsAffected", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => param.Direction = ParameterDirection.Input)
                    .Message);
        }
    }

    public abstract class RelationalComplexTypeTestBase(RelationalModelBuilderFixture fixture) : ComplexTypeTestBase(fixture)
    {
        [Fact]
        public virtual void Can_use_TPH()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<Product>()
                .Ignore<IndexedClass>()
                .Entity<ComplexPropertiesBase>();

            modelBuilder
                .Entity<ComplexProperties>()
                .ComplexProperty(e => e.Customer)
                .Ignore(c => c.Details)
                .Ignore(c => c.Orders)
                .Property(c => c.Name).IsRequired();

            var model = modelBuilder.FinalizeModel();
            var complexProperty = model.FindEntityType(typeof(ComplexProperties))!.GetComplexProperties().Single();
            var property = complexProperty.ComplexType.FindProperty(nameof(Customer.Name))!;

            Assert.True(property.IsColumnNullable());
        }

        [Fact]
        public virtual void Can_use_table_splitting()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.HasDefaultSchema("dbo");

            modelBuilder.Entity<Order>().SplitToTable(
                "OrderDetails", s =>
                {
                    s.ExcludeFromMigrations();
                    var propertyBuilder = s.Property(o => o.CustomerId);
                    var columnBuilder = propertyBuilder.HasColumnName("id");
                    if (columnBuilder is IInfrastructure<ColumnBuilder<int?>> genericBuilder)
                    {
                        Assert.IsType<PropertyBuilder<int?>>(genericBuilder.Instance.GetInfrastructure<PropertyBuilder<int?>>());
                        Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(genericBuilder.GetInfrastructure().Overrides);
                    }
                    else
                    {
                        var nonGenericBuilder = (IInfrastructure<ColumnBuilder>)columnBuilder;
                        Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                        Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(nonGenericBuilder.Instance.Overrides);
                    }
                });
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.False(entity.IsTableExcludedFromMigrations());
            Assert.False(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.True(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("OrderDetails", "dbo")));
            Assert.Same(
                entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails", "dbo")));

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.Table("OrderDetails", "dbo")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.Table("OrderDetails", "dbo")));
        }

        [Fact]
        public virtual void Can_use_table_splitting_with_schema()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<Order>().ToTable("Order", "dbo")
                .SplitToTable(
                    "OrderDetails", "sch", s =>
                        s.ExcludeFromMigrations()
                            .Property(o => o.CustomerId).HasColumnName("id"));
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.False(entity.IsTableExcludedFromMigrations());
            Assert.False(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.True(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Same(
                entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(Order), "Order"),
                Assert.Throws<InvalidOperationException>(() => entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("Order")))
                    .Message);

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.Table("Order", "dbo")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.Table("OrderDetails", "sch")));
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.Table("Order")));
        }

        [Fact]
        public virtual void Can_use_view_splitting()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<Order>().ToView("Order")
                .SplitToView(
                    "OrderDetails", s =>
                    {
                        var propertyBuilder = s.Property(o => o.CustomerId);
                        var columnBuilder = propertyBuilder.HasColumnName("id");
                        if (columnBuilder is IInfrastructure<ViewColumnBuilder<int?>> genericBuilder)
                        {
                            Assert.IsType<PropertyBuilder<int?>>(genericBuilder.Instance.GetInfrastructure<PropertyBuilder<int?>>());
                            Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(genericBuilder.GetInfrastructure().Overrides);
                        }
                        else
                        {
                            var nonGenericBuilder = (IInfrastructure<ViewColumnBuilder>)columnBuilder;
                            Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                            Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(nonGenericBuilder.Instance.Overrides);
                        }
                    });
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.Same(entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.View("OrderDetails")));

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.View("Order")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.View("OrderDetails")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.View("OrderDetails")));
        }

        [Fact]
        public virtual void Can_use_view_splitting_with_schema()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<Order>().ToView("Order", "dbo")
                .SplitToView(
                    "OrderDetails", "sch", s =>
                        s.Property(o => o.CustomerId).HasColumnName("id"));
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.Same(
                entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.View("OrderDetails", "sch")));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(Order), "Order"),
                Assert.Throws<InvalidOperationException>(() => entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.View("Order")))
                    .Message);

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.View("Order", "dbo")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.View("OrderDetails", "sch")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.View("OrderDetails", "sch")));
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.View("Order")));
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_return_and_parameter_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureRowsAffectedReturnConflictingParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedParameter()
                            .HasRowsAffectedReturnValue()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_return_and_result_column_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureRowsAffectedReturnConflictingParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedResultColumn()
                            .HasRowsAffectedReturnValue()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_parameter_and_return_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedReturnValue()
                            .HasRowsAffectedParameter()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_result_column_and_return_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedResultColumn("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedReturnValue()
                            .HasRowsAffectedResultColumn()))
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_result_column_and_parameter_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedResultColumn("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedParameter()
                            .HasRowsAffectedResultColumn()))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_rows_affected_result_column_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .UpdateUsingStoredProcedure(s => s.HasRowsAffectedResultColumn()).Metadata.GetUpdateStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedResultColumn("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(sproc.AddRowsAffectedResultColumn)
                    .Message);
        }

        [Fact]
        public virtual void Conflicting_sproc_rows_affected_parameter_and_result_column_throw()
        {
            var modelBuilder = CreateModelBuilder();

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<BookLabel>()
                        .UpdateUsingStoredProcedure(s => s.HasRowsAffectedResultColumn()
                            .HasRowsAffectedParameter()))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_rows_affected_parameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .UpdateUsingStoredProcedure(s => s.HasRowsAffectedParameter()).Metadata.GetUpdateStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateRowsAffectedParameter("BookLabel_Update"),
                Assert.Throws<InvalidOperationException>(sproc.AddRowsAffectedParameter)
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_parameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasParameter(b => b.Id)).Metadata.GetInsertStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateParameter("Id", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => sproc.AddParameter("Id"))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_original_value_parameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id)).Metadata.GetInsertStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateOriginalValueParameter("Id", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => sproc.AddOriginalValueParameter("Id"))
                    .Message);
        }

        [Fact]
        public virtual void Duplicate_sproc_result_column_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var sproc = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasResultColumn(b => b.Id)).Metadata.GetInsertStoredProcedure()!;

            Assert.Equal(
                RelationalStrings.StoredProcedureDuplicateResultColumn("Id", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => sproc.AddResultColumn("Id"))
                    .Message);
        }

        [Fact]
        public virtual void Configuring_direction_on_RowsAffectedParameter_throws()
        {
            var modelBuilder = CreateModelBuilder();

            var param = modelBuilder.Entity<BookLabel>()
                .InsertUsingStoredProcedure(s => s.HasRowsAffectedParameter()).Metadata.GetInsertStoredProcedure()!.Parameters.Single();

            Assert.Equal(
                RelationalStrings.StoredProcedureParameterInvalidConfiguration("Direction", "RowsAffected", "BookLabel_Insert"),
                Assert.Throws<InvalidOperationException>(() => param.Direction = ParameterDirection.Input)
                    .Message);
        }

        [Fact]
        public virtual void Complex_property_mapped_to_json_with_nested_complex_properties()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<Order>()
                .Ignore<IndexedClass>()
                .Entity<ComplexProperties>()
                .ComplexProperty(
                    e => e.Customer, b =>
                    {
                        b.ToJson("customer_data");
                        b.Ignore(c => c.Orders);
                    });

            var model = modelBuilder.FinalizeModel();
            var complexProperty = model.FindEntityType(typeof(ComplexProperties))!.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.True(complexType.IsMappedToJson());
            Assert.Equal("customer_data", complexType.GetContainerColumnName());

            var nestedComplexProperty = complexType.FindComplexProperty(nameof(Customer.Details));
            Assert.NotNull(nestedComplexProperty);
            Assert.True(nestedComplexProperty.ComplexType.IsMappedToJson());
        }

        [Fact]
        public virtual void Complex_property_mapped_to_json_uses_property_name_when_column_name_not_specified()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<Order>()
                .Ignore<IndexedClass>()
                .Entity<ComplexProperties>()
                .ComplexProperty(
                    e => e.Customer, b =>
                    {
                        b.ToJson();
                        b.Ignore(c => c.Details);
                        b.Ignore(c => c.Orders);
                    });

            var model = modelBuilder.FinalizeModel();
            var complexProperty = model.FindEntityType(typeof(ComplexProperties))!.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.True(complexType.IsMappedToJson());
            Assert.Equal(nameof(ComplexProperties.Customer), complexType.GetContainerColumnName());
        }

        // Complex collections must be mapped to JSON
        public override void Complex_properties_can_be_configured_by_type()
            => Assert.Throws<InvalidOperationException>(base.Complex_properties_can_be_configured_by_type);

        [Fact]
        public virtual void Complex_type_discriminator_mapped_to_json_has_default_json_property_name()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<Order>()
                .Ignore<IndexedClass>()
                .Entity<ComplexProperties>()
                .ComplexProperty(
                    e => e.Customer, b =>
                    {
                        b.ToJson("customer_data");
                        b.Ignore(c => c.Details);
                        b.Ignore(c => c.Orders);
                        b.HasDiscriminator<string>("CustomerType");
                        // Issue #31250
                        // .HasValue<Customer>("Customer")
                        // .HasValue<SpecialCustomer>("Special")
                        // .HasValue<OtherCustomer>("Other");
                    });

            var model = modelBuilder.FinalizeModel();
            var complexProperty = model.FindEntityType(typeof(ComplexProperties))!.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.True(complexType.IsMappedToJson());
            Assert.Equal("customer_data", complexType.GetContainerColumnName());

            var discriminatorProperty = complexType.FindDiscriminatorProperty();
            Assert.NotNull(discriminatorProperty);
            Assert.Equal("CustomerType", discriminatorProperty.Name);
            Assert.Equal("$type", discriminatorProperty.GetJsonPropertyName());
        }

        [Fact]
        public virtual void Complex_property_mapped_to_json_can_specify_column_type()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<Product>()
                .Ignore<IndexedClass>()
                .Entity<ComplexProperties>()
                .ComplexProperty(
                    e => e.Customer, b =>
                    {
                        b.ToJson("customer_data");
                        b.HasColumnType("jsonb");
                        b.Ignore(c => c.Details);
                        b.Ignore(c => c.Orders);
                    });

            var model = modelBuilder.FinalizeModel();
            var complexProperty = model.FindEntityType(typeof(ComplexProperties))!.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.True(complexType.IsMappedToJson());
            Assert.Equal("customer_data", complexType.GetContainerColumnName());
            Assert.Equal("jsonb", complexType.GetContainerColumnType());
        }

        [Fact]
        public virtual void Convention_complex_type_builder_can_configure_json_mapping()
        {
            var modelBuilder = CreateModelBuilder();
            var complexProperty = modelBuilder.Entity<JsonEntityWithJsonPropertyNames>()
                .ComplexProperty(e => e.Details).Metadata;
            var complexTypeBuilder = ((IConventionComplexType)complexProperty.ComplexType).Builder;

            Assert.True(complexTypeBuilder.CanSetContainerColumnName("details", fromDataAnnotation: true));
            Assert.Same(complexTypeBuilder, complexTypeBuilder.HasContainerColumnName("details", fromDataAnnotation: true));
            Assert.False(complexTypeBuilder.CanSetContainerColumnName("other", fromDataAnnotation: false));
            Assert.Null(complexTypeBuilder.HasContainerColumnName("other", fromDataAnnotation: false));
            Assert.True(complexTypeBuilder.CanSetContainerColumnType("jsonb", fromDataAnnotation: true));
            Assert.Same(complexTypeBuilder, complexTypeBuilder.HasContainerColumnType("jsonb", fromDataAnnotation: true));
            Assert.False(complexTypeBuilder.CanSetContainerColumnType("text", fromDataAnnotation: false));
            Assert.Null(complexTypeBuilder.HasContainerColumnType("text", fromDataAnnotation: false));
            Assert.True(complexTypeBuilder.CanSetJsonPropertyName(null, fromDataAnnotation: true));
            Assert.Same(complexTypeBuilder, complexTypeBuilder.HasJsonPropertyName(null, fromDataAnnotation: true));

            var propertyBuilder = ((IConventionProperty)complexProperty.ComplexType.FindProperty(nameof(JsonComplexWithJsonPropertyNames.Title))!)
                .Builder;
            Assert.True(propertyBuilder.CanSetJsonPropertyName("title", fromDataAnnotation: true));
            Assert.Same(propertyBuilder, propertyBuilder.HasJsonPropertyName("title", fromDataAnnotation: true));
            Assert.False(propertyBuilder.CanSetJsonPropertyName("other", fromDataAnnotation: false));
            Assert.Null(propertyBuilder.HasJsonPropertyName("other", fromDataAnnotation: false));

            var model = modelBuilder.FinalizeModel();
            var complexType = model.FindEntityType(typeof(JsonEntityWithJsonPropertyNames))!
                .FindComplexProperty(nameof(JsonEntityWithJsonPropertyNames.Details))!.ComplexType;

            Assert.Equal("details", complexType.GetContainerColumnName());
            Assert.Equal("jsonb", complexType.GetContainerColumnType());
            Assert.Equal("title", complexType.FindProperty(nameof(JsonComplexWithJsonPropertyNames.Title))!.GetJsonPropertyName());
        }

        [Fact]
        public virtual void Convention_entity_type_builder_can_configure_container_column()
        {
            var modelBuilder = CreateModelBuilder();
            var entityType = modelBuilder.Entity<JsonEntityWithJsonPropertyNames>()
                .OwnsOne(e => e.Details).Metadata.DeclaringEntityType;
            var entityTypeBuilder = ((IConventionEntityType)entityType).Builder;

            Assert.True(entityTypeBuilder.CanSetContainerColumnName("details", fromDataAnnotation: true));
            Assert.Same(entityTypeBuilder, entityTypeBuilder.HasContainerColumnName("details", fromDataAnnotation: true));
            Assert.False(entityTypeBuilder.CanSetContainerColumnName("other", fromDataAnnotation: false));
            Assert.Null(entityTypeBuilder.HasContainerColumnName("other", fromDataAnnotation: false));
            Assert.True(entityTypeBuilder.CanSetContainerColumnType("jsonb", fromDataAnnotation: true));
            Assert.Same(entityTypeBuilder, entityTypeBuilder.HasContainerColumnType("jsonb", fromDataAnnotation: true));
            Assert.False(entityTypeBuilder.CanSetContainerColumnType("text", fromDataAnnotation: false));
            Assert.Null(entityTypeBuilder.HasContainerColumnType("text", fromDataAnnotation: false));

            Assert.Equal("details", entityTypeBuilder.Metadata.GetContainerColumnName());
            Assert.Equal("jsonb", entityTypeBuilder.Metadata.GetContainerColumnType());
        }

        [Fact]
        public virtual void Complex_property_mapped_to_json_uses_JsonPropertyNameAttribute_for_nested_complex_properties()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<JsonEntityWithJsonPropertyNames>()
                .ComplexProperty(
                    e => e.Details, b =>
                    {
                        b.ToJson("details");
                        b.ComplexProperty(d => d.Author);
                        b.ComplexCollection(d => d.Tags);
                    });

            var model = modelBuilder.FinalizeModel();
            var detailsProperty = model.FindEntityType(typeof(JsonEntityWithJsonPropertyNames))!.FindComplexProperty(
                nameof(JsonEntityWithJsonPropertyNames.Details))!;
            var detailsType = detailsProperty.ComplexType;

            Assert.Equal("details", detailsType.GetContainerColumnName());
            Assert.Equal("d", detailsProperty.GetJsonPropertyName());
            Assert.Equal("t", detailsType.FindProperty(nameof(JsonComplexWithJsonPropertyNames.Title))!.GetJsonPropertyName());

            var authorProperty = detailsType.FindComplexProperty(nameof(JsonComplexWithJsonPropertyNames.Author))!;
            Assert.Equal("a", authorProperty.GetJsonPropertyName());
            Assert.Equal(
                "n", authorProperty.ComplexType.FindProperty(nameof(JsonNestedWithJsonPropertyName.Name))!.GetJsonPropertyName());

            var tagsProperty = detailsType.FindComplexProperty(nameof(JsonComplexWithJsonPropertyNames.Tags))!;
            Assert.True(tagsProperty.IsCollection);
            Assert.Equal("tg", tagsProperty.GetJsonPropertyName());
            Assert.Equal(
                "n", tagsProperty.ComplexType.FindProperty(nameof(JsonNestedWithJsonPropertyName.Name))!.GetJsonPropertyName());
        }

        [Fact]
        public virtual void JsonPropertyNameAttribute_on_nested_complex_properties_can_be_overridden()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<JsonEntityWithJsonPropertyNames>()
                .ComplexProperty(
                    e => e.Details, b =>
                    {
                        b.ToJson("details");
                        b.ComplexProperty(d => d.Author, ab => ab.HasJsonPropertyName("author"));
                        b.ComplexCollection(d => d.Tags, tb => tb.HasJsonPropertyName(null));
                    });

            var model = modelBuilder.FinalizeModel();
            var detailsType = model.FindEntityType(typeof(JsonEntityWithJsonPropertyNames))!.FindComplexProperty(
                nameof(JsonEntityWithJsonPropertyNames.Details))!.ComplexType;

            Assert.Equal(
                "author", detailsType.FindComplexProperty(nameof(JsonComplexWithJsonPropertyNames.Author))!.GetJsonPropertyName());
            Assert.Equal(
                nameof(JsonComplexWithJsonPropertyNames.Tags),
                detailsType.FindComplexProperty(nameof(JsonComplexWithJsonPropertyNames.Tags))!.GetJsonPropertyName());
        }

        [Fact]
        public virtual void JsonPropertyNameAttribute_on_complex_properties_is_configured_when_not_mapped_to_json()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<JsonEntityWithJsonPropertyNames>()
                .ComplexProperty(
                    e => e.Details, b =>
                    {
                        b.ComplexProperty(d => d.Author);
                        b.Ignore(d => d.Tags);
                    });

            var model = modelBuilder.FinalizeModel();
            var detailsProperty = model.FindEntityType(typeof(JsonEntityWithJsonPropertyNames))!.FindComplexProperty(
                nameof(JsonEntityWithJsonPropertyNames.Details))!;
            var authorProperty = detailsProperty.ComplexType.FindComplexProperty(nameof(JsonComplexWithJsonPropertyNames.Author))!;

            Assert.False(detailsProperty.ComplexType.IsMappedToJson());
            Assert.Equal("d", detailsProperty.GetJsonPropertyName());
            Assert.Equal("d", detailsProperty.ComplexType.FindAnnotation(RelationalAnnotationNames.JsonPropertyName)?.Value);
            Assert.Equal("a", authorProperty.GetJsonPropertyName());
            Assert.Equal("a", authorProperty.ComplexType.FindAnnotation(RelationalAnnotationNames.JsonPropertyName)?.Value);
        }
    }

    public abstract class RelationalComplexCollectionTestBase(RelationalModelBuilderFixture fixture) : ComplexCollectionTestBase(fixture)
    {
        protected override TestComplexCollectionBuilder<TElement> ConfigureComplexCollection<TElement>(
            TestComplexCollectionBuilder<TElement> builder)
            => builder.ToJson();

        public override void Dotted_complex_collection_string_configures_nested_collection()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<IndexedClass>()
                .Ignore<StreetAddress>()
                .Entity<ComplexProperties>(b =>
                {
                    b.Ignore(e => e.Customers);
                    b.ComplexProperty(
                        e => e.Customer, cb =>
                        {
                            cb.ToJson();
                            cb.Ignore(c => c.Orders);
                            cb.Ignore(c => c.Details);
                        });
                    b.ComplexCollection<List<SpecialOrder>, SpecialOrder>(
                        "Customer.SomeOrders", ob =>
                        {
                            ob.Ignore(o => o.Customer);
                            ob.Ignore(o => o.Products);
                            ob.Ignore(o => o.Details);
                            ob.Ignore(o => o.OrderCombination);
                            ob.Ignore(o => o.SpecialCustomer);
                            ob.Ignore(o => o.BackOrder);
                            ob.Ignore(o => o.SpecialOrderCombination);
                            ob.Ignore(o => o.ShippingAddress);
                        });
                });

            var model = modelBuilder.FinalizeModel();
            var entityType = model.FindEntityType(typeof(ComplexProperties))!;
            var customerType = entityType.FindComplexProperty("Customer")!.ComplexType;
            var someOrdersComplex = customerType.FindComplexProperty("SomeOrders");

            Assert.NotNull(someOrdersComplex);
            Assert.True(someOrdersComplex!.IsCollection);
        }

        [Fact]
        public virtual void Complex_collection_mapped_to_json_uses_property_name_when_column_name_not_specified()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<Order>()
                .Ignore<IndexedClass>()
                .Entity<ComplexProperties>()
                .ComplexCollection(
                    e => e.QuarksCollection, b => b.ToJson());

            var model = modelBuilder.FinalizeModel();
            var complexProperty = model.FindEntityType(typeof(ComplexProperties))!.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.True(complexType.IsMappedToJson());
            Assert.Equal(nameof(ComplexProperties.QuarksCollection), complexType.GetContainerColumnName());
        }

        [Fact]
        public virtual void ComplexCollection_can_have_nested_complex_properties_mapped_to_json()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<JsonEntityWithNesting>(b =>
            {
                b.ComplexProperty(
                    e => e.OwnedReference1, cp =>
                    {
                        cp.ToJson("CustomOwnedReference1");
                        cp.Ignore(x => x.Reference2);
                        cp.Ignore(x => x.Collection2);
                        cp.ComplexProperty(
                            x => x.Reference1, np => np.HasJsonPropertyName("CustomNestedReference"));
                        cp.ComplexCollection(
                            x => x.Collection1, nc => nc.HasJsonPropertyName("CustomNestedCollection"));
                    });
                b.ComplexProperty(
                    e => e.OwnedReference2, cp =>
                    {
                        cp.ToJson("CustomOwnedReference2");
                        cp.Ignore(x => x.Reference1);
                        cp.Ignore(x => x.Collection1);
                        cp.ComplexProperty(
                            x => x.Reference2, np => np.HasJsonPropertyName("CustomNestedReference2"));
                        cp.ComplexCollection(
                            x => x.Collection2, nc => nc.HasJsonPropertyName("CustomNestedCollection2"));
                    });

                b.ComplexCollection(
                    e => e.OwnedCollection1, cp =>
                    {
                        cp.ToJson("CustomOwnedCollection1");
                        cp.Ignore(x => x.Reference2);
                        cp.Ignore(x => x.Collection2);
                        cp.ComplexProperty(
                            x => x.Reference1, np => np.HasJsonPropertyName("CustomNestedReference3"));
                        cp.ComplexCollection(
                            x => x.Collection1, nc => nc.HasJsonPropertyName("CustomNestedCollection3"));
                    });
                b.ComplexCollection(
                    e => e.OwnedCollection2, cp =>
                    {
                        cp.ToJson("CustomOwnedCollection2");
                        cp.Ignore(x => x.Reference1);
                        cp.Ignore(x => x.Collection1);
                        cp.ComplexProperty(
                            x => x.Reference2, np => np.HasJsonPropertyName("CustomNestedReference4"));
                        cp.ComplexCollection(
                            x => x.Collection2, nc => nc.HasJsonPropertyName("CustomNestedCollection4"));
                    });
            });

            var model = modelBuilder.FinalizeModel();
            var entityType = model.FindEntityType(typeof(JsonEntityWithNesting))!;

            var complexProperty1 = entityType.FindComplexProperty("OwnedReference1")!;
            Assert.True(complexProperty1.ComplexType.IsMappedToJson());
            Assert.Equal("CustomOwnedReference1", complexProperty1.ComplexType.GetContainerColumnName());
            Assert.Null(complexProperty1.GetJsonPropertyName());

            var complexProperty2 = entityType.FindComplexProperty("OwnedReference2")!;
            Assert.True(complexProperty2.ComplexType.IsMappedToJson());
            Assert.Equal("CustomOwnedReference2", complexProperty2.ComplexType.GetContainerColumnName());
            Assert.Null(complexProperty2.GetJsonPropertyName());

            var complexCollectionProperty1 = entityType.FindComplexProperty("OwnedCollection1")!;
            Assert.True(complexCollectionProperty1.ComplexType.IsMappedToJson());
            Assert.Equal("CustomOwnedCollection1", complexCollectionProperty1.ComplexType.GetContainerColumnName());
            Assert.Null(complexCollectionProperty1.GetJsonPropertyName());

            var complexCollectionProperty2 = entityType.FindComplexProperty("OwnedCollection2")!;
            Assert.True(complexCollectionProperty2.ComplexType.IsMappedToJson());
            Assert.Equal("CustomOwnedCollection2", complexCollectionProperty2.ComplexType.GetContainerColumnName());
            Assert.Null(complexCollectionProperty2.GetJsonPropertyName());

            var nestedRef1 = complexProperty1.ComplexType.FindComplexProperty("Reference1")!;
            Assert.Equal("CustomNestedReference", nestedRef1.GetJsonPropertyName());

            var nestedCol1 = complexProperty1.ComplexType.FindComplexProperty("Collection1")!;
            Assert.Equal("CustomNestedCollection", nestedCol1.GetJsonPropertyName());

            var nestedRef3 = complexCollectionProperty1.ComplexType.FindComplexProperty("Reference1")!;
            Assert.Equal("CustomNestedReference3", nestedRef3.GetJsonPropertyName());

            var nestedCol3 = complexCollectionProperty1.ComplexType.FindComplexProperty("Collection1")!;
            Assert.Equal("CustomNestedCollection3", nestedCol3.GetJsonPropertyName());

            // Verify that no complex properties have the JsonPropertyName annotation directly
            foreach (var complexProperty in entityType.GetComplexProperties())
            {
                Assert.Null(complexProperty.FindAnnotation(RelationalAnnotationNames.JsonPropertyName));
                foreach (var nestedComplexProperty in complexProperty.ComplexType.GetComplexProperties())
                {
                    Assert.Null(nestedComplexProperty.FindAnnotation(RelationalAnnotationNames.JsonPropertyName));
                }
            }
        }

        [Fact]
        public virtual void Complex_collection_mapped_to_json_can_specify_column_type()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Ignore<Order>()
                .Ignore<IndexedClass>()
                .Entity<ComplexProperties>()
                .ComplexCollection(
                    e => e.QuarksCollection, b =>
                    {
                        b.ToJson("quarks_data");
                        b.HasColumnType("jsonb");
                    });

            var model = modelBuilder.FinalizeModel();
            var complexProperty = model.FindEntityType(typeof(ComplexProperties))!.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.True(complexType.IsMappedToJson());
            Assert.Equal("quarks_data", complexType.GetContainerColumnName());
            Assert.Equal("jsonb", complexType.GetContainerColumnType());
        }
    }

    public abstract class RelationalInheritanceTestBase(RelationalModelBuilderFixture fixture) : InheritanceTestBase(fixture)
    {
        [Fact]
        public virtual void Can_use_table_splitting()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Entity<Order>().SplitToTable(
                "OrderDetails", s =>
                {
                    s.ExcludeFromMigrations();
                    var propertyBuilder = s.Property(o => o.CustomerId);
                    var columnBuilder = propertyBuilder.HasColumnName("id");
                    if (columnBuilder is IInfrastructure<ColumnBuilder<int?>> genericBuilder)
                    {
                        Assert.IsType<PropertyBuilder<int?>>(genericBuilder.Instance.GetInfrastructure<PropertyBuilder<int?>>());
                        Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(genericBuilder.GetInfrastructure().Overrides);
                    }
                    else
                    {
                        var nonGenericBuilder = (IInfrastructure<ColumnBuilder>)columnBuilder;
                        Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                        Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(nonGenericBuilder.Instance.Overrides);
                    }
                });
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var model = modelBuilder.FinalizeModel();

            var entity = model.FindEntityType(typeof(Order))!;

            Assert.False(entity.IsTableExcludedFromMigrations());
            Assert.False(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("Order")));
            Assert.True(entity.IsTableExcludedFromMigrations(StoreObjectIdentifier.Table("OrderDetails")));
            Assert.Same(entity.GetMappingFragments().Single(), entity.FindMappingFragment(StoreObjectIdentifier.Table("OrderDetails")));

            var customerId = entity.FindProperty(nameof(Order.CustomerId))!;
            Assert.Equal("CustomerId", customerId.GetColumnName());
            Assert.Null(customerId.GetColumnName(StoreObjectIdentifier.Table("Order")));
            Assert.Equal("id", customerId.GetColumnName(StoreObjectIdentifier.Table("OrderDetails")));
            Assert.Same(customerId.GetOverrides().Single(), customerId.FindOverrides(StoreObjectIdentifier.Table("OrderDetails")));
        }
    }

    public abstract class RelationalOneToManyTestBase(RelationalModelBuilderFixture fixture) : OneToManyTestBase(fixture)
    {
        [Fact]
        public virtual void Can_exclude_foreign_key_from_migrations_for_one_to_many()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Entity<Customer>().HasMany(e => e.Orders).WithOne(e => e.Customer)
                .ExcludeForeignKeyFromMigrations();

            var model = modelBuilder.FinalizeModel();

            var foreignKey = model.FindEntityType(typeof(Order))!.GetForeignKeys()
                .Single(fk => fk.PrincipalEntityType.ClrType == typeof(Customer));

            Assert.True(foreignKey.IsExcludedFromMigrations());
        }
    }

    public abstract class RelationalManyToOneTestBase(RelationalModelBuilderFixture fixture) : ManyToOneTestBase(fixture)
    {
        [Fact]
        public virtual void Can_exclude_foreign_key_from_migrations_for_many_to_one()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Entity<Order>().HasOne(e => e.Customer).WithMany(e => e.Orders)
                .ExcludeForeignKeyFromMigrations();

            var model = modelBuilder.FinalizeModel();

            var foreignKey = model.FindEntityType(typeof(Order))!.GetForeignKeys()
                .Single(fk => fk.PrincipalEntityType.ClrType == typeof(Customer));

            Assert.True(foreignKey.IsExcludedFromMigrations());
        }
    }

    public abstract class RelationalOneToOneTestBase(RelationalModelBuilderFixture fixture) : OneToOneTestBase(fixture)
    {
        [Fact]
        public virtual void Can_exclude_foreign_key_from_migrations_for_one_to_one()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder
                .Entity<Order>().HasOne(e => e.Details).WithOne(e => e.Order)
                .HasPrincipalKey<Order>(e => e.OrderId)
                .ExcludeForeignKeyFromMigrations();

            var model = modelBuilder.FinalizeModel();

            var foreignKey = model.FindEntityType(typeof(OrderDetails))!.GetForeignKeys().Single();

            Assert.True(foreignKey.IsExcludedFromMigrations());
        }
    }

    public abstract class RelationalManyToManyTestBase(RelationalModelBuilderFixture fixture) : ManyToManyTestBase(fixture)
    {
        [Fact]
        public virtual void Can_exclude_foreign_key_from_migrations_for_many_to_many()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Ignore<ProductCategory>();

            modelBuilder.Entity<Product>()
                .HasMany(e => e.Categories)
                .WithMany(e => e.Products)
                .UsingEntity(
                    right => right.HasOne<Category>().WithMany().ExcludeForeignKeyFromMigrations(),
                    left => left.HasOne<Product>().WithMany().ExcludeForeignKeyFromMigrations());

            var model = modelBuilder.FinalizeModel();

            var joinEntityType = model.GetEntityTypes()
                .Single(e => e.ClrType == typeof(Dictionary<string, object>) && e.Name.Contains("Category"));
            foreach (var foreignKey in joinEntityType.GetForeignKeys())
            {
                Assert.True(foreignKey.IsExcludedFromMigrations());
            }
        }

        [Fact] // Issue #27990
        public virtual void Can_use_ForeignKeyAttribute_with_InversePropertyAttribute()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<MotorArt>(entity => entity.HasMany(d => d.MotorBauArt)
                .WithMany(p => p.MotorArt)
                .UsingEntity<Dictionary<string, object>>("MotorArtXMotorBauart"));

            var model = modelBuilder.FinalizeModel();

            Assert.Collection(
                model.GetEntityTypes(),
                e =>
                {
                    Assert.Equal("FuelTypeMotorArt", e.ShortName());
                    Assert.Collection(e.GetProperties(), p => Assert.Equal("FuelTypeId", p.Name), p => Assert.Equal("MotorArtId", p.Name));
                    Assert.Collection(
                        e.GetKeys(), k => Assert.Collection(
                            k.Properties,
                            p => Assert.Equal("FuelTypeId", p.Name),
                            p => Assert.Equal("MotorArtId", p.Name)));
                    Assert.Collection(
                        e.GetForeignKeys(), k =>
                        {
                            Assert.Equal("FuelType", k.PrincipalEntityType.ShortName());
                            Assert.Collection(k.Properties, p => Assert.Equal("FuelTypeId", p.Name));
                            Assert.Collection(k.PrincipalKey.Properties, p => Assert.Equal("FuelTypeId", p.Name));
                        }, k =>
                        {
                            Assert.Equal("MotorArt", k.PrincipalEntityType.ShortName());
                            Assert.Collection(k.Properties, p => Assert.Equal("MotorArtId", p.Name));
                            Assert.Collection(k.PrincipalKey.Properties, p => Assert.Equal("MotorArtId", p.Name));
                        });
                    Assert.Empty(e.GetNavigations());
                    Assert.Empty(e.GetSkipNavigations());
                },
                e =>
                {
                    Assert.Equal("FuelType", e.ShortName());
                    Assert.Collection(e.GetKeys(), k => Assert.Collection(k.Properties, p => Assert.Equal("FuelTypeId", p.Name)));
                    Assert.Collection(e.GetProperties(), p => Assert.Equal("FuelTypeId", p.Name), p => Assert.Equal("Bezeichnung", p.Name));
                    Assert.Empty(e.GetForeignKeys());
                    Assert.Empty(e.GetNavigations());
                    Assert.Collection(e.GetSkipNavigations(), n => Assert.Equal("MotorArt", n.Name));
                },
                e =>
                {
                    Assert.Equal("MotorArt", e.ShortName());
                    Assert.Collection(e.GetKeys(), k => Assert.Collection(k.Properties, p => Assert.Equal("MotorArtId", p.Name)));
                    Assert.Collection(e.GetProperties(), p => Assert.Equal("MotorArtId", p.Name));
                    Assert.Empty(e.GetForeignKeys());
                    Assert.Empty(e.GetNavigations());
                    Assert.Collection(
                        e.GetSkipNavigations(),
                        n => Assert.Equal("FuelType", n.Name),
                        n => Assert.Equal("MotorBauArt", n.Name));
                },
                e =>
                {
                    Assert.Equal("MotorBauart", e.ShortName());
                    Assert.Collection(e.GetKeys(), k => Assert.Collection(k.Properties, p => Assert.Equal("MotorBauartId", p.Name)));
                    Assert.Collection(e.GetProperties(), p => Assert.Equal("MotorBauartId", p.Name));
                    Assert.Empty(e.GetForeignKeys());
                    Assert.Empty(e.GetNavigations());
                    Assert.Collection(e.GetSkipNavigations(), n => Assert.Equal("MotorArt", n.Name));
                },
                e =>
                {
                    Assert.Equal("MotorArtXMotorBauart", e.ShortName());
                    Assert.Collection(
                        e.GetProperties(),
                        p => Assert.Equal("MotorArtId", p.Name),
                        p => Assert.Equal("MotorBauArtId", p.Name));
                    Assert.Collection(
                        e.GetKeys(), k => Assert.Collection(
                            k.Properties,
                            p => Assert.Equal("MotorArtId", p.Name),
                            p => Assert.Equal("MotorBauArtId", p.Name)));
                    Assert.Collection(
                        e.GetForeignKeys(), k =>
                        {
                            Assert.Equal("MotorArt", k.PrincipalEntityType.ShortName());
                            Assert.Collection(k.Properties, p => Assert.Equal("MotorArtId", p.Name));
                            Assert.Collection(k.PrincipalKey.Properties, p => Assert.Equal("MotorArtId", p.Name));
                        }, k =>
                        {
                            Assert.Equal("MotorBauart", k.PrincipalEntityType.ShortName());
                            Assert.Collection(k.Properties, p => Assert.Equal("MotorBauArtId", p.Name));
                            Assert.Collection(k.PrincipalKey.Properties, p => Assert.Equal("MotorBauartId", p.Name));
                        });
                    Assert.Empty(e.GetNavigations());
                    Assert.Empty(e.GetSkipNavigations());
                });
        }

        [Table("FuelType", Schema = "dbo"), Index("Bezeichnung", Name = "Key_Fueltype", IsUnique = true)]
        protected class FuelType
        {
            [Key]
            public int FuelTypeId { get; set; }

            [StringLength(255)]
            public string Bezeichnung { get; set; } = null!;

            [ForeignKey("FuelTypeId"), InverseProperty("FuelType")]
            public virtual ICollection<MotorArt> MotorArt { get; set; } = new HashSet<MotorArt>();
        }

        [Table("MotorArt", Schema = "Bib")]
        protected class MotorArt
        {
            [Key]
            public int MotorArtId { get; set; }

            [StringLength(255), ForeignKey("MotorArtId"), InverseProperty("MotorArt")]
            public virtual ICollection<FuelType> FuelType { get; set; } = new HashSet<FuelType>();

            [ForeignKey("MotorArtId"), InverseProperty("MotorArt")]
            public virtual ICollection<MotorBauart> MotorBauArt { get; set; } = new HashSet<MotorBauart>();
        }

        [Table("MotorBauart", Schema = "Bib")]
        protected class MotorBauart
        {
            [Key]
            public int MotorBauartId { get; set; }

            [ForeignKey("MotorBauArtId"), InverseProperty("MotorBauArt")]
            public virtual ICollection<MotorArt> MotorArt { get; set; } = new HashSet<MotorArt>();
        }
    }

    public abstract class RelationalOwnedTypesTestBase(RelationalModelBuilderFixture fixture) : OwnedTypesTestBase(fixture)
    {
        [Fact]
        public virtual void Can_exclude_foreign_key_from_migrations_for_owned_type()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Ignore<AnotherBookLabel>();
            modelBuilder.Ignore<SpecialBookLabel>();
            modelBuilder.Ignore<BookDetails>();

            modelBuilder.Entity<Book>().OwnsOne(
                b => b.Label, lb =>
                {
                    lb.Ignore(l => l.Book);
                    lb.WithOwner().ExcludeForeignKeyFromMigrations();
                });
            modelBuilder.Entity<Book>()
                .OwnsOne(b => b.AlternateLabel);

            var model = modelBuilder.FinalizeModel();

            var ownedType = model.FindEntityType(typeof(BookLabel), nameof(Book.Label), model.FindEntityType(typeof(Book))!)!;
            var foreignKey = ownedType.GetForeignKeys().Single();

            Assert.True(foreignKey.IsOwnership);
            Assert.True(foreignKey.IsExcludedFromMigrations());
        }

        [Fact]
        public virtual void Can_use_table_splitting_with_owned_reference()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Ignore<AnotherBookLabel>();
            modelBuilder.Ignore<SpecialBookLabel>();
            modelBuilder.Ignore<BookDetails>();

            modelBuilder.Entity<Book>().OwnsOne(
                b => b.Label, lb =>
                {
                    lb.Ignore(l => l.Book);
                    lb.Property<string>("ShadowProp");

                    lb.SplitToTable(
                        "BookLabelDetails", s =>
                        {
                            var propertyBuilder = s.Property(o => o.Id);
                            var columnBuilder = propertyBuilder.HasColumnName("bid");
                            if (columnBuilder is IInfrastructure<ColumnBuilder<int>> genericBuilder)
                            {
                                Assert.IsType<PropertyBuilder<int>>(genericBuilder.Instance.GetInfrastructure<PropertyBuilder<int>>());
                                Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(genericBuilder.GetInfrastructure().Overrides);
                            }
                            else
                            {
                                var nonGenericBuilder = (IInfrastructure<ColumnBuilder>)columnBuilder;
                                Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                                Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(nonGenericBuilder.Instance.Overrides);
                            }
                        });
                });
            modelBuilder.Entity<Book>()
                .OwnsOne(b => b.AlternateLabel);

            var model = modelBuilder.Model;

            Assert.Equal(2, model.GetEntityTypes().Count(e => e.ClrType == typeof(BookLabel)));
            Assert.Equal(3, model.GetEntityTypes().Count());

            var book = model.FindEntityType(typeof(Book))!;
            var bookOwnership1 = book.FindNavigation(nameof(Book.Label))!.ForeignKey;
            var bookOwnership2 = book.FindNavigation(nameof(Book.AlternateLabel))!.ForeignKey;
            Assert.NotSame(bookOwnership1.DeclaringEntityType, bookOwnership2.DeclaringEntityType);

            var splitTable = StoreObjectIdentifier.Table("BookLabelDetails");
            var fragment = bookOwnership1.DeclaringEntityType.GetMappingFragments().Single();
            Assert.Same(fragment, bookOwnership1.DeclaringEntityType.FindMappingFragment(splitTable));
            Assert.Same(fragment, bookOwnership1.DeclaringEntityType.GetMappingFragments(StoreObjectType.Table).Single());

            Assert.True(((IConventionEntityTypeMappingFragment)fragment).IsInModel);
            Assert.Same(bookOwnership1.DeclaringEntityType, fragment.EntityType);

            var bookId = bookOwnership1.DeclaringEntityType.FindProperty(nameof(BookLabel.Id))!;
            Assert.Equal("Id", bookId.GetColumnName());
            Assert.Null(bookId.GetColumnName(StoreObjectIdentifier.Table("Book")));
            Assert.Equal("bid", bookId.GetColumnName(splitTable));

            var overrides = bookId.GetOverrides().Single();
            Assert.Same(overrides, bookId.FindOverrides(splitTable));
            Assert.True(((IConventionRelationalPropertyOverrides)overrides).IsInModel);
            Assert.Same(bookId, overrides.Property);

            var readOnlyModel = modelBuilder.FinalizeModel();

            Assert.Equal(2, readOnlyModel.GetEntityTypes().Count(e => e.ClrType == typeof(BookLabel)));
            Assert.Equal(3, readOnlyModel.GetEntityTypes().Count());
        }

        [Fact]
        public virtual void Can_configure_foreign_keys_for_particular_tables()
        {
            var modelBuilder = CreateModelBuilder();
            modelBuilder.Ignore<Product>();
            modelBuilder.Ignore<OrderCombination>();
            modelBuilder.Entity<Customer>().Ignore(c => c.Details).Ignore(c => c.Orders);
            modelBuilder.Entity<Order>(b =>
            {
                b.HasOne(o => o.Customer).WithMany();
                b.ToTable("Orders", t => t.ForeignKey(o => o.Customer).HasConstraintName("FK_Order"));
                b.SplitToTable(
                    "OrdersSplit", t =>
                    {
                        t.Property(o => o.AnotherCustomerId);
                        t.ForeignKey(typeof(Order).FullName!, nameof(Order.OrderId)).HasConstraintName("FK_OrderSplit");
                    });
                b.OwnsOne(
                    o => o.Details, d =>
                    {
                        d.WithOwner(e => e.Order).HasForeignKey(e => e.OrderId);
                        d.HasKey(e => e.Id);
                        d.Property<string>("Notes");
                        d.ToTable("Details", t => t.ForeignKey(e => e.Order).HasConstraintName("FK_Details"));
                        d.SplitToTable(
                            "DetailsSplit", t =>
                            {
                                t.Property<string>("Notes");
                                t.ForeignKey(e => e.Id).HasConstraintName("FK_DetailsSplit");
                            });
                    });
            });

            var model = modelBuilder.FinalizeModel();

            Assert.Equal(
                ["FK_Details", "FK_DetailsSplit", "FK_Order", "FK_OrderSplit"],
                model.GetRelationalModel().Tables.SelectMany(t => t.ForeignKeyConstraints).Select(c => c.Name)
                    .Order(StringComparer.Ordinal));
        }

        [Fact]
        public virtual void Can_use_view_splitting_with_owned_collection()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Ignore<Product>();
            modelBuilder.Entity<Customer>().OwnsMany(
                c => c.Orders,
                r =>
                {
                    r.Ignore(o => o.OrderCombination);
                    r.Ignore(o => o.Details);
                    r.Property<string>("ShadowProp");

                    r.ToView("Order");
                    r.SplitToView(
                        "OrderDetails", s =>
                        {
                            var propertyBuilder = s.Property(o => o.AnotherCustomerId);
                            var columnBuilder = propertyBuilder.HasColumnName("cid");
                            if (columnBuilder is IInfrastructure<ViewColumnBuilder<Guid>> genericBuilder)
                            {
                                Assert.IsType<PropertyBuilder<Guid>>(genericBuilder.Instance.GetInfrastructure<PropertyBuilder<Guid>>());
                                Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(genericBuilder.GetInfrastructure().Overrides);
                            }
                            else
                            {
                                var nonGenericBuilder = (IInfrastructure<ViewColumnBuilder>)columnBuilder;
                                Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                                Assert.IsAssignableFrom<IMutableRelationalPropertyOverrides>(nonGenericBuilder.Instance.Overrides);
                            }
                        });
                });

            var model = modelBuilder.FinalizeModel();

            var ownership = model.FindEntityType(typeof(Customer))!.FindNavigation(nameof(Customer.Orders))!.ForeignKey;
            var owned = ownership.DeclaringEntityType;
            Assert.True(ownership.IsOwnership);

            var splitView = StoreObjectIdentifier.View("OrderDetails");
            var fragment = owned.GetMappingFragments().Single();
            Assert.Same(fragment, owned.FindMappingFragment(splitView));
            Assert.Same(fragment, owned.GetMappingFragments(StoreObjectType.View).Single());

            Assert.True(((IConventionEntityTypeMappingFragment)fragment).IsInModel);
            Assert.Same(owned, fragment.EntityType);

            var anotherCustomerId = owned.FindProperty(nameof(Order.AnotherCustomerId))!;
            Assert.Equal("AnotherCustomerId", anotherCustomerId.GetColumnName());
            Assert.Null(anotherCustomerId.GetColumnName(StoreObjectIdentifier.View("Order")));
            Assert.Equal("cid", anotherCustomerId.GetColumnName(splitView));

            var overrides = anotherCustomerId.GetOverrides().Single();
            Assert.Same(overrides, anotherCustomerId.FindOverrides(splitView));
            Assert.True(((IConventionRelationalPropertyOverrides)overrides).IsInModel);
            Assert.Same(anotherCustomerId, overrides.Property);
        }

        [Fact]
        public virtual void Can_use_sproc_mapping_with_owned_reference()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Ignore<AnotherBookLabel>();
            modelBuilder.Ignore<SpecialBookLabel>();
            modelBuilder.Ignore<BookDetails>();

            modelBuilder.Entity<Book>().OwnsOne(
                b => b.Label, lb =>
                {
                    lb.Ignore(l => l.Book);
                    lb.Ignore(s => s.SpecialBookLabel);

                    lb.Property(l => l.Id).ValueGeneratedOnUpdate();

                    lb.InsertUsingStoredProcedure(s => s
                            .HasAnnotation("foo", "bar1")
                            .HasParameter(b => b.Id)
                            .HasParameter(b => b.BookId, p => p.HasName("InsertId")))
                        .UpdateUsingStoredProcedure(s => s
                            .HasAnnotation("foo", "bar2")
                            .HasOriginalValueParameter(b => b.Id)
                            .HasOriginalValueParameter(
                                b => b.BookId, p =>
                                {
                                    var parameterBuilder = p.HasName("UpdateId");
                                    var nonGenericBuilder = (IInfrastructure<StoredProcedureParameterBuilder>)parameterBuilder;
                                    Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                                })
                            .HasResultColumn(
                                b => b.Id, p =>
                                {
                                    var nonGenericBuilder = (IInfrastructure<StoredProcedureResultColumnBuilder>)p;
                                    Assert.IsAssignableFrom<PropertyBuilder>(nonGenericBuilder.Instance.GetInfrastructure());
                                }))
                        .DeleteUsingStoredProcedure(s => s
                            .HasAnnotation("foo", "bar3")
                            .HasOriginalValueParameter(b => b.BookId, p => p.HasName("DeleteId")));
                });
            modelBuilder.Entity<Book>()
                .OwnsOne(b => b.AlternateLabel);

            modelBuilder.Entity<Book>().OwnsOne(
                b => b.Label, lb =>
                {
                    lb.InsertUsingStoredProcedure("Insert", s => { });
                    lb.UpdateUsingStoredProcedure("Update", "dbo", s => { });
                    lb.DeleteUsingStoredProcedure("BookLabel_Delete", s => { });
                });

            var model = modelBuilder.FinalizeModel();

            Assert.Equal(2, model.GetEntityTypes().Count(e => e.ClrType == typeof(BookLabel)));
            Assert.Equal(3, model.GetEntityTypes().Count());

            var book = model.FindEntityType(typeof(Book))!;
            var bookOwnership1 = book.FindNavigation(nameof(Book.Label))!.ForeignKey;
            var bookOwnership2 = book.FindNavigation(nameof(Book.AlternateLabel))!.ForeignKey;
            Assert.NotSame(bookOwnership1.DeclaringEntityType, bookOwnership2.DeclaringEntityType);

            var insertSproc = bookOwnership1.DeclaringEntityType.GetInsertStoredProcedure()!;
            Assert.Equal("Insert", insertSproc.Name);
            Assert.Null(insertSproc.Schema);
            Assert.Equal(["Id", "BookId"], insertSproc.Parameters.Select(p => p.PropertyName));
            Assert.Empty(insertSproc.ResultColumns);
            Assert.Equal("bar1", insertSproc["foo"]);
            Assert.Same(bookOwnership1.DeclaringEntityType, insertSproc.EntityType);

            var updateSproc = bookOwnership1.DeclaringEntityType.GetUpdateStoredProcedure()!;
            Assert.Equal("Update", updateSproc.Name);
            Assert.Equal("dbo", updateSproc.Schema);
            Assert.Equal(["Id", "BookId"], updateSproc.Parameters.Select(p => p.PropertyName));
            Assert.Equal(["Id"], updateSproc.ResultColumns.Select(p => p.Name));
            Assert.Equal("bar2", updateSproc["foo"]);
            Assert.Same(bookOwnership1.DeclaringEntityType, updateSproc.EntityType);

            var deleteSproc = bookOwnership1.DeclaringEntityType.GetDeleteStoredProcedure()!;
            Assert.Equal("BookLabel_Delete", deleteSproc.Name);
            Assert.Null(deleteSproc.Schema);
            Assert.Equal(["BookId"], deleteSproc.Parameters.Select(p => p.PropertyName));
            Assert.Empty(deleteSproc.ResultColumns);
            Assert.Equal("bar3", deleteSproc["foo"]);
            Assert.Same(bookOwnership1.DeclaringEntityType, deleteSproc.EntityType);

            var bookId = bookOwnership1.DeclaringEntityType.FindProperty(nameof(BookLabel.BookId))!;
            Assert.Empty(bookId.GetOverrides());
            Assert.Equal(
                "BookId",
                bookId.GetColumnName(
                    StoreObjectIdentifier.Create(bookOwnership1.DeclaringEntityType, StoreObjectType.InsertStoredProcedure)!.Value));
            Assert.Equal(
                "BookId",
                bookId.GetColumnName(
                    StoreObjectIdentifier.Create(bookOwnership1.DeclaringEntityType, StoreObjectType.UpdateStoredProcedure)!.Value));
            Assert.Equal(
                "BookId",
                bookId.GetColumnName(
                    StoreObjectIdentifier.Create(bookOwnership1.DeclaringEntityType, StoreObjectType.DeleteStoredProcedure)!.Value));

            Assert.Null(bookOwnership2.DeclaringEntityType.GetInsertStoredProcedure());
            Assert.Null(bookOwnership2.DeclaringEntityType.GetUpdateStoredProcedure());
            Assert.Null(bookOwnership2.DeclaringEntityType.GetDeleteStoredProcedure());
        }

        public override void Can_configure_owned_type()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Product>();

            var ownedBuilder = modelBuilder.Entity<OtherCustomer>().OwnsOne(c => c.Details)
                .ToTable(
                    "OtherCustomerDetails", tb =>
                        tb.HasCheckConstraint("CK_CustomerDetails_T", "AlternateKey <> 0").HasName("CK_Guid"));
            ownedBuilder.Property(d => d.CustomerId);
            ownedBuilder.HasIndex(d => d.CustomerId);
            ownedBuilder.WithOwner(d => (OtherCustomer?)d.Customer)
                .HasPrincipalKey(c => c.AlternateKey);

            modelBuilder.Entity<SpecialCustomer>().OwnsOne(
                c => c.Details, b =>
                {
                    b.ToTable(
                        "SpecialCustomerDetails", tb =>
                            tb.HasCheckConstraint("CK_CustomerDetails_T", "AlternateKey <> 0").HasName("CK_Guid"));
                    b.Property(d => d.CustomerId);
                    b.HasIndex(d => d.CustomerId);
                    b.WithOwner(d => (SpecialCustomer?)d.Customer)
                        .HasPrincipalKey(c => c.AlternateKey);
                });

            var model = modelBuilder.FinalizeModel();

            var owner1 = model.FindEntityType(typeof(OtherCustomer))!;
            Assert.Equal(typeof(OtherCustomer).FullName, owner1.Name);
            AssertOwnership(owner1);

            var owner2 = model.FindEntityType(typeof(SpecialCustomer))!;
            Assert.Equal(typeof(SpecialCustomer).FullName, owner2.Name);
            AssertOwnership(owner2);

            Assert.Null(model.FindEntityType(typeof(CustomerDetails)));
            Assert.Equal(2, model.GetEntityTypes().Count(e => e.ClrType == typeof(CustomerDetails)));

            static void AssertOwnership(IEntityType owner)
            {
                var ownership1 = owner.FindNavigation(nameof(Customer.Details))!.ForeignKey;
                Assert.True(ownership1.IsOwnership);
                Assert.Equal(nameof(Customer.Details), ownership1.PrincipalToDependent?.Name);
                Assert.Equal("CustomerAlternateKey", ownership1.Properties.Single().Name);
                Assert.Equal(nameof(Customer.AlternateKey), ownership1.PrincipalKey.Properties.Single().Name);
                var owned = ownership1.DeclaringEntityType;
                Assert.Equal(owner.ShortName() + "Details", owned.GetTableName());
                var checkConstraint = owned.GetCheckConstraints().Single();
                Assert.Same(owned, checkConstraint.EntityType);
                Assert.Equal("CK_CustomerDetails_T", checkConstraint.ModelName);
                Assert.Equal("AlternateKey <> 0", checkConstraint.Sql);
                Assert.Equal("CK_Guid", checkConstraint.Name);
                Assert.Single(owned.GetForeignKeys());
                var index = owned.GetIndexes().Single();
                Assert.Same(owned, index.DeclaringEntityType);
                Assert.Equal(nameof(CustomerDetails.CustomerId), index.Properties.Single().Name);
                Assert.Equal(
                    ["CustomerAlternateKey", nameof(CustomerDetails.CustomerId), nameof(CustomerDetails.Id)],
                    owned.GetProperties().Select(p => p.Name));
            }
        }

        public override void Can_configure_owned_type_key()
        {
            var modelBuilder = CreateModelBuilder();
            var model = modelBuilder.Model;

            modelBuilder.Entity<Customer>().OwnsOne(c => c.Details)
                .ToTable("Details")
                .HasKey(c => c.Id);

            modelBuilder.FinalizeModel();

            var owner = model.FindEntityType(typeof(Customer))!;
            var owned = owner.FindNavigation(nameof(Customer.Details))!.ForeignKey.DeclaringEntityType;
            Assert.Equal(
                new[] { nameof(CustomerDetails.Id), nameof(CustomerDetails.CustomerId) },
                owned.GetProperties().Select(p => p.Name).ToArray());
            Assert.Equal(nameof(CustomerDetails.Id), owned.FindPrimaryKey()!.Properties.Single().Name);
        }

        [Fact]
        public virtual void Json_complex_properties_on_owned_type_sharing_owner_table_are_prefixed_by_default()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<OwnerOfOwnedWithComplex>(b =>
            {
                b.ToTable("Owners");
                b.ToView("OwnersView");
                b.OwnsOne(
                    e => e.Owned, ob =>
                    {
                        ob.ComplexProperty(o => o.Complex, cb => cb.ToJson());
                        ob.ComplexCollection(o => o.ComplexCollection, cb => cb.ToJson("Items"));
                    });
                b.OwnsMany(
                    e => e.OwnedCollection, ob =>
                    {
                        ob.ComplexProperty(o => o.Complex, cb => cb.ToJson());
                        ob.ComplexCollection(o => o.ComplexCollection, cb => cb.ToJson());
                    });
            });

            var model = modelBuilder.FinalizeModel();

            var owner = model.FindEntityType(typeof(OwnerOfOwnedWithComplex))!;
            var owned = owner.FindNavigation(nameof(OwnerOfOwnedWithComplex.Owned))!.TargetEntityType;
            var complex = owned.FindComplexProperty(nameof(OwnedWithComplex.Complex))!;
            var complexCollection = owned.FindComplexProperty(nameof(OwnedWithComplex.ComplexCollection))!;
            Assert.Equal(nameof(OwnedWithComplex.Complex), complex.ComplexType.GetContainerColumnName());

            var table = owned.GetTableMappings().Single().Table;
            Assert.Equal("Owners", table.Name);
            Assert.Equal("Owned_Complex", table.FindColumn(complex)!.Name);
            Assert.Equal("Items", table.FindColumn(complexCollection)!.Name);

            var view = owned.GetViewMappings().Single().View;
            Assert.Equal("OwnersView", view.Name);
            Assert.Equal("Owned_Complex", view.FindColumn(complex)!.Name);
            Assert.Equal("Items", view.FindColumn(complexCollection)!.Name);

            // The owned collection is mapped to its own table, so the names aren't prefixed
            var ownedCollection = owner.FindNavigation(nameof(OwnerOfOwnedWithComplex.OwnedCollection))!.TargetEntityType;
            var ownedCollectionTable = ownedCollection.GetTableMappings().Single().Table;
            Assert.Equal(
                nameof(OwnedWithComplex.Complex),
                ownedCollectionTable.FindColumn(ownedCollection.FindComplexProperty(nameof(OwnedWithComplex.Complex))!)!.Name);
            Assert.Equal(
                nameof(OwnedWithComplex.ComplexCollection),
                ownedCollectionTable.FindColumn(ownedCollection.FindComplexProperty(nameof(OwnedWithComplex.ComplexCollection))!)!
                    .Name);
        }

        [Fact]
        public virtual void Json_complex_properties_on_owned_type_sharing_owner_table_keep_explicit_name_equal_to_property_name()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<OwnerOfOwnedWithComplex>(b =>
            {
                b.ToTable("Owners");
                b.ToView("OwnersView");
                b.Ignore(e => e.OwnedCollection);
                b.OwnsOne(
                    e => e.Owned, ob =>
                    {
                        ob.ComplexProperty(o => o.Complex, cb => cb.ToJson(nameof(OwnedWithComplex.Complex)));
                        ob.ComplexCollection(
                            o => o.ComplexCollection, cb =>
                            {
                                cb.ToJson();
                                cb.ToJson(nameof(OwnedWithComplex.ComplexCollection));
                            });
                    });
            });

            var model = modelBuilder.FinalizeModel();

            var owned = model.FindEntityType(typeof(OwnerOfOwnedWithComplex))!
                .FindNavigation(nameof(OwnerOfOwnedWithComplex.Owned))!.TargetEntityType;
            var complex = owned.FindComplexProperty(nameof(OwnedWithComplex.Complex))!;
            var complexCollection = owned.FindComplexProperty(nameof(OwnedWithComplex.ComplexCollection))!;

            var table = owned.GetTableMappings().Single().Table;
            Assert.Equal(nameof(OwnedWithComplex.Complex), table.FindColumn(complex)!.Name);
            Assert.Equal(nameof(OwnedWithComplex.ComplexCollection), table.FindColumn(complexCollection)!.Name);

            var view = owned.GetViewMappings().Single().View;
            Assert.Equal(nameof(OwnedWithComplex.Complex), view.FindColumn(complex)!.Name);
            Assert.Equal(nameof(OwnedWithComplex.ComplexCollection), view.FindColumn(complexCollection)!.Name);
        }

        [Fact]
        public virtual void Json_complex_properties_on_owned_type_keep_container_column_changed_after_ToJson()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<OwnerOfOwnedWithComplex>(b =>
            {
                b.Ignore(e => e.OwnedCollection);
                b.OwnsOne(
                    e => e.Owned, ob =>
                    {
                        ob.ComplexProperty(
                            o => o.Complex, cb =>
                            {
                                cb.ToJson();
                                cb.Metadata.ComplexType.SetContainerColumnName(null);
                            });
                        ob.ComplexCollection(
                            o => o.ComplexCollection, cb =>
                            {
                                cb.ToJson();
                                cb.Metadata.ComplexType.SetContainerColumnName("Items");
                            });
                    });
            });

            var model = modelBuilder.FinalizeModel();

            var owned = model.FindEntityType(typeof(OwnerOfOwnedWithComplex))!
                .FindNavigation(nameof(OwnerOfOwnedWithComplex.Owned))!.TargetEntityType;
            Assert.False(owned.FindComplexProperty(nameof(OwnedWithComplex.Complex))!.ComplexType.IsMappedToJson());
            Assert.Equal(
                "Items",
                owned.GetTableMappings().Single().Table
                    .FindColumn(owned.FindComplexProperty(nameof(OwnedWithComplex.ComplexCollection))!)!.Name);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public virtual void Json_complex_properties_on_owned_type_are_prefixed_by_default_based_on_final_table_mapping(bool sharesOwnerTable)
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<OwnerOfOwnedWithComplex>(b =>
            {
                b.ToTable("Owners");
                b.Ignore(e => e.OwnedCollection);
                b.OwnsOne(
                    e => e.Owned, ob =>
                    {
                        // Configure the JSON columns while the owned type is mapped to a different table than its final one
                        if (sharesOwnerTable)
                        {
                            ob.ToTable("Owned");
                        }

                        ob.ComplexProperty(o => o.Complex, cb => cb.ToJson());
                        ob.ComplexCollection(o => o.ComplexCollection, cb => cb.ToJson());
                        ob.ToTable(sharesOwnerTable ? "Owners" : "Owned");
                    });
            });

            var model = modelBuilder.FinalizeModel();

            var owned = model.FindEntityType(typeof(OwnerOfOwnedWithComplex))!
                .FindNavigation(nameof(OwnerOfOwnedWithComplex.Owned))!.TargetEntityType;
            var table = owned.GetTableMappings().Single().Table;
            var prefix = sharesOwnerTable ? "Owned_" : string.Empty;
            Assert.Equal(
                prefix + nameof(OwnedWithComplex.Complex),
                table.FindColumn(owned.FindComplexProperty(nameof(OwnedWithComplex.Complex))!)!.Name);
            Assert.Equal(
                prefix + nameof(OwnedWithComplex.ComplexCollection),
                table.FindColumn(owned.FindComplexProperty(nameof(OwnedWithComplex.ComplexCollection))!)!.Name);
        }

        [Theory]
        [InlineData(CollectionNullability.Nullable, true, null, true)]
        [InlineData(CollectionNullability.NonNullable, true, null, false)]
        [InlineData(CollectionNullability.Oblivious, true, null, false)]
        [InlineData(CollectionNullability.GetterOnly, true, null, false)]
        [InlineData(CollectionNullability.Nullable, false, null, false)]
        [InlineData(CollectionNullability.Nullable, true, true, false)]
        [InlineData(CollectionNullability.NonNullable, true, false, true)]
        [InlineData(CollectionNullability.Oblivious, true, false, true)]
        [InlineData(CollectionNullability.RequiredAttribute, true, null, false)]
        public virtual void Owned_collection_nullability_is_configured_by_annotation_and_IsRequired(
            CollectionNullability nullability,
            bool mapToJson,
            bool? required,
            bool expectedNullable)
        {
            var modelBuilder = CreateModelBuilder();

            switch (nullability)
            {
                case CollectionNullability.Nullable:
                    Configure(modelBuilder.Entity<NullableJsonItemsOwner>(), e => e.Items);
                    break;
                case CollectionNullability.NonNullable:
                    Configure(modelBuilder.Entity<NonNullableJsonItemsOwner>(), e => e.Items);
                    break;
                case CollectionNullability.Oblivious:
                    Configure(modelBuilder.Entity<ObliviousJsonItemsOwner>(), e => e.Items);
                    break;
                case CollectionNullability.GetterOnly:
                    // A stored null couldn't be materialized without a setter or a backing field
                    Configure(modelBuilder.Entity<GetterOnlyJsonItemsOwner>(), e => e.Items);
                    break;
                case CollectionNullability.RequiredAttribute:
                    Configure(modelBuilder.Entity<RequiredJsonItemsOwner>(), e => e.Items);
                    break;
            }

            var model = modelBuilder.FinalizeModel();

            var navigation = model.GetEntityTypes().Single(e => e.FindOwnership() == null)
                .FindNavigation(nameof(NullableJsonItemsOwner.Items))!;
            Assert.Equal(!expectedNullable, navigation.ForeignKey.IsRequiredDependent);

            void Configure<TOwner>(TestEntityTypeBuilder<TOwner> builder, Expression<Func<TOwner, IEnumerable<JsonItem>?>> items)
                where TOwner : class
            {
                builder.OwnsMany(
                    items, b =>
                    {
                        if (mapToJson)
                        {
                            b.ToJson();
                        }
                    });

                if (required != null)
                {
                    builder.Navigation(items).IsRequired(required.Value);
                }
            }
        }

        [Fact]
        public virtual void Owned_collections_nested_in_json_can_be_null_when_annotated_as_nullable()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<JsonItemsReferenceOwner>().OwnsOne(
                e => e.Reference, b =>
                {
                    b.ToJson();
                    b.OwnsMany(r => r.NullableItems);
                    b.OwnsMany(r => r.Items);
                });
            modelBuilder.Entity<JsonItemsDerivedOwner>().OwnsMany(e => e.Items, b => b.ToJson());

            var model = modelBuilder.FinalizeModel();

            var reference = model.FindEntityType(typeof(JsonItemsReferenceOwner))!.FindNavigation(nameof(JsonItemsReferenceOwner.Reference))!;
            Assert.False(reference.IsCollection);
            Assert.False(reference.TargetEntityType.FindNavigation(nameof(JsonItemsReference.NullableItems))!.ForeignKey.IsRequiredDependent);
            Assert.True(reference.TargetEntityType.FindNavigation(nameof(JsonItemsReference.Items))!.ForeignKey.IsRequiredDependent);
            Assert.False(
                model.FindEntityType(typeof(JsonItemsDerivedOwner))!.FindNavigation(nameof(JsonItemsDerivedOwner.Items))!.ForeignKey.IsRequiredDependent);
        }

        [Fact]
        public virtual void Collection_that_is_not_owned_is_not_nullable_by_convention()
        {
            var modelBuilder = CreateModelBuilder(c => c.Conventions.Add(_ => new MakeAllNavigationsOptionalConvention()));

            modelBuilder.Entity<JsonItemsForeignKeyOwner>().HasMany(e => e.Children).WithOne();

            var model = modelBuilder.FinalizeModel();

            // Conventions can only configure owned collections, which can be stored inline with their owner
            var navigation = model.FindEntityType(typeof(JsonItemsForeignKeyOwner))!
                .FindNavigation(nameof(JsonItemsForeignKeyOwner.Children))!;
            Assert.False(navigation.ForeignKey.IsOwnership);
            Assert.Null(((IConventionForeignKey)navigation.ForeignKey).GetIsRequiredDependentConfigurationSource());
        }

        [Fact]
        public virtual void Owned_collection_nested_in_json_can_be_configured_as_optional()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<JsonItemsReferenceOwner>().OwnsOne(
                e => e.Reference, b =>
                {
                    b.ToJson();
                    b.OwnsMany(r => r.Items);
                    b.OwnsMany(r => r.NullableItems);
                    b.Navigation(r => r.Items).IsRequired(false);
                    b.Navigation(r => r.NullableItems).IsRequired();
                });
            modelBuilder.Ignore<JsonItemsDerivedOwner>();

            var model = modelBuilder.FinalizeModel();

            var reference = model.FindEntityType(typeof(JsonItemsReferenceOwner))!
                .FindNavigation(nameof(JsonItemsReferenceOwner.Reference))!.TargetEntityType;
            Assert.False(reference.FindNavigation(nameof(JsonItemsReference.Items))!.ForeignKey.IsRequiredDependent);
            Assert.True(reference.FindNavigation(nameof(JsonItemsReference.NullableItems))!.ForeignKey.IsRequiredDependent);
        }

        [Fact]
        public virtual void Required_attribute_on_owned_collection_is_not_ignored()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<RequiredJsonItemsOwner>().OwnsMany(e => e.Items, b => b.ToJson());

            var model = modelBuilder.FinalizeModel();

            var navigation = model.FindEntityType(typeof(RequiredJsonItemsOwner))!.FindNavigation(nameof(RequiredJsonItemsOwner.Items))!;
            Assert.True(navigation.ForeignKey.IsRequiredDependent);
            Assert.Equal(
                ConfigurationSource.DataAnnotation, ((IConventionNavigation)navigation).ForeignKey.GetIsRequiredDependentConfigurationSource());
            Assert.DoesNotContain(
                modelBuilder.ModelLoggerFactory.Log, l => l.Id == CoreEventId.RequiredAttributeOnCollection);
        }

        [Fact]
        public virtual void Optional_owned_collection_that_is_mapped_to_a_table_throws()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<NullableJsonItemsOwner>().OwnsMany(e => e.Items);
            modelBuilder.Entity<NullableJsonItemsOwner>().Navigation(e => e.Items).IsRequired(false);

            Assert.Equal(
                RelationalStrings.NullableCollectionNavigationNotMappedToJson(
                    nameof(NullableJsonItemsOwner.Items), nameof(NullableJsonItemsOwner)),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.FinalizeModel()).Message);
        }

        [Fact]
        public virtual void Optional_owned_collection_throws_when_it_is_no_longer_mapped_to_json()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<NullableJsonItemsOwner>().OwnsMany(e => e.Items, b => b.ToJson());
            modelBuilder.Entity<NullableJsonItemsOwner>().Navigation(e => e.Items).IsRequired(false);
            modelBuilder.Entity<NullableJsonItemsOwner>().OwnsMany(e => e.Items, b => b.ToJson(null));

            Assert.Equal(
                RelationalStrings.NullableCollectionNavigationNotMappedToJson(
                    nameof(NullableJsonItemsOwner.Items), nameof(NullableJsonItemsOwner)),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.FinalizeModel()).Message);
        }

        [Fact]
        public virtual void Required_owned_collection_that_is_mapped_to_a_table_is_allowed()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<NullableJsonItemsOwner>().OwnsMany(e => e.Items);
            modelBuilder.Entity<NullableJsonItemsOwner>().Navigation(e => e.Items).IsRequired();

            var model = modelBuilder.FinalizeModel();

            var navigation = model.FindEntityType(typeof(NullableJsonItemsOwner))!.FindNavigation(nameof(NullableJsonItemsOwner.Items))!;
            Assert.True(navigation.ForeignKey.IsRequiredDependent);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public virtual void IsRequired_on_a_collection_that_is_not_owned_throws(bool required)
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<JsonItemsForeignKeyOwner>().HasMany(e => e.Children).WithOne();
            // It doesn't configure the relationship, so it is an error rather than being ignored
            Assert.Equal(
                CoreStrings.NonOwnedCollectionNavigationIsRequired(
                    nameof(JsonItemsForeignKeyOwner.Children), nameof(JsonItemsForeignKeyOwner)),
                Assert.Throws<InvalidOperationException>(
                    () => modelBuilder.Entity<JsonItemsForeignKeyOwner>().Navigation(e => e.Children).IsRequired(required)).Message);
        }

        [Fact]
        public virtual void Owned_collection_configured_as_optional_stays_optional_when_reconfigured()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<JsonItemsForeignKeyOwner>().OwnsMany(e => e.Children);
            modelBuilder.Entity<JsonItemsForeignKeyOwner>().Navigation(e => e.Children).IsRequired(false);
            modelBuilder.Entity<JsonItemsForeignKeyOwner>().OwnsMany(e => e.Children, b => b.ToJson());

            var model = modelBuilder.FinalizeModel();

            var navigation = model.FindEntityType(typeof(JsonItemsForeignKeyOwner))!
                .FindNavigation(nameof(JsonItemsForeignKeyOwner.Children))!;
            Assert.True(navigation.ForeignKey.IsOwnership);
            Assert.False(navigation.ForeignKey.IsRequiredDependent);
            Assert.Equal(ConfigurationSource.Explicit, ((IConventionNavigation)navigation).ForeignKey.GetIsRequiredDependentConfigurationSource());
            Assert.Contains("Collection Nullable", navigation.ToDebugString());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public virtual void IsRequired_on_an_owned_collection_can_be_changed(bool requiredFirst)
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<NullableJsonItemsOwner>().OwnsMany(e => e.Items, b => b.ToJson());
            modelBuilder.Entity<NullableJsonItemsOwner>().Navigation(e => e.Items).IsRequired(requiredFirst);
            modelBuilder.Entity<NullableJsonItemsOwner>().Navigation(e => e.Items).IsRequired(!requiredFirst);

            var model = modelBuilder.FinalizeModel();

            var navigation = model.FindEntityType(typeof(NullableJsonItemsOwner))!.FindNavigation(nameof(NullableJsonItemsOwner.Items))!;
            Assert.Equal(!requiredFirst, navigation.ForeignKey.IsRequiredDependent);
            Assert.Equal(ConfigurationSource.Explicit, ((IConventionNavigation)navigation).ForeignKey.GetIsRequiredDependentConfigurationSource());
            Assert.Equal(requiredFirst, navigation.ToDebugString().Contains("Collection Nullable"));
        }

        [Fact]
        public virtual void Optional_getter_only_collection_without_backing_field_throws()
        {
            var modelBuilder = CreateModelBuilder();

            modelBuilder.Entity<GetterOnlyJsonItemsOwner>().OwnsMany(e => e.Items, b => b.ToJson());
            modelBuilder.Entity<GetterOnlyJsonItemsOwner>().Navigation(e => e.Items).IsRequired(false);

            Assert.Equal(
                CoreStrings.NullableCollectionNavigationNoSetter(
                    nameof(GetterOnlyJsonItemsOwner.Items), nameof(GetterOnlyJsonItemsOwner)),
                Assert.Throws<InvalidOperationException>(() => modelBuilder.FinalizeModel()).Message);
        }

        private class MakeAllNavigationsOptionalConvention : IModelFinalizingConvention
        {
            public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
            {
                foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
                {
                    foreach (var navigation in entityType.GetDeclaredNavigations())
                    {
                        navigation.Builder.IsRequired(false);
                    }
                }
            }
        }
    }

    public enum CollectionNullability
    {
        Nullable,
        NonNullable,
        Oblivious,
        GetterOnly,
        RequiredAttribute
    }

    protected class RequiredJsonItemsOwner
    {
        public int Id { get; set; }

        [Required]
        public List<JsonItem>? Items { get; set; }
    }

    protected class NullableJsonItemsOwner
    {
        public int Id { get; set; }
        public List<JsonItem>? Items { get; set; }
    }

    protected class NonNullableJsonItemsOwner
    {
        public int Id { get; set; }
        public List<JsonItem> Items { get; set; } = null!;
    }

#nullable disable
    protected class ObliviousJsonItemsOwner
    {
        public int Id { get; set; }
        public List<JsonItem> Items { get; set; }
    }
#nullable restore

    protected class GetterOnlyJsonItemsOwner
    {
        // The name doesn't match the navigation, so it isn't found as its backing field
        private readonly List<JsonItem> _store = [];

        public int Id { get; set; }

        public List<JsonItem>? Items
            => _store;
    }

    protected class JsonItemsReferenceOwner
    {
        public int Id { get; set; }
        public JsonItemsReference? Reference { get; set; }
    }

    protected class JsonItemsReference
    {
        public List<JsonItem> Items { get; set; } = null!;
        public List<JsonItem>? NullableItems { get; set; }
    }

    protected class JsonItemsDerivedOwner : JsonItemsReferenceOwner
    {
        public List<JsonItem>? Items { get; set; }
    }

    protected class JsonItemsForeignKeyOwner
    {
        public int Id { get; set; }
        public List<JsonItemsForeignKeyChild>? Children { get; set; }
    }

    protected class JsonItemsForeignKeyChild
    {
        public int Id { get; set; }
    }

    protected class JsonItem
    {
        public string? Name { get; set; }
    }

    protected class JsonEntity
    {
        public int Id { get; set; }
        public string? Name { get; set; }

        public OwnedEntity? OwnedReference1 { get; set; }
        public OwnedEntity? OwnedReference2 { get; set; }

        public List<OwnedEntity>? OwnedCollection1 { get; set; }
        public List<OwnedEntity>? OwnedCollection2 { get; set; }
    }

    protected class OwnedEntity
    {
        public DateTime Date { get; set; }
        public double Fraction { get; set; }
        public MyJsonEnum Enum { get; set; }
    }

    protected enum MyJsonEnum
    {
        One,
        Two,
        Three,
    }

    protected class JsonEntityInheritanceBase
    {
        public int Id { get; set; }
        public OwnedEntity? OwnedReferenceOnBase { get; set; }
        public List<OwnedEntity>? OwnedCollectionOnBase { get; set; }
    }

    protected class JsonEntityInheritanceDerived : JsonEntityInheritanceBase
    {
        public string? Name { get; set; }
        public OwnedEntity? OwnedReferenceOnDerived { get; set; }
        public List<OwnedEntity>? OwnedCollectionOnDerived { get; set; }
    }

    protected class OwnedEntityExtraLevel
    {
        public DateTime Date { get; set; }
        public double Fraction { get; set; }
        public MyJsonEnum Enum { get; set; }

        public OwnedEntity? Reference1 { get; set; }
        public OwnedEntity? Reference2 { get; set; }
        public List<OwnedEntity>? Collection1 { get; set; }
        public List<OwnedEntity>? Collection2 { get; set; }
    }

    protected class JsonEntityWithNesting
    {
        public int Id { get; set; }
        public string? Name { get; set; }

        public OwnedEntityExtraLevel? OwnedReference1 { get; set; }
        public OwnedEntityExtraLevel? OwnedReference2 { get; set; }
        public List<OwnedEntityExtraLevel>? OwnedCollection1 { get; set; }
        public List<OwnedEntityExtraLevel>? OwnedCollection2 { get; set; }
    }

    protected class JsonEntityWithJsonPropertyNames
    {
        public int Id { get; set; }

        [JsonPropertyName("d")]
        public JsonComplexWithJsonPropertyNames Details { get; set; } = null!;
    }

    protected class JsonComplexWithJsonPropertyNames
    {
        [JsonPropertyName("t")]
        public string? Title { get; set; }

        [JsonPropertyName("a")]
        public JsonNestedWithJsonPropertyName Author { get; set; } = null!;

        [JsonPropertyName("tg")]
        public List<JsonNestedWithJsonPropertyName> Tags { get; set; } = [];
    }

    protected class JsonNestedWithJsonPropertyName
    {
        [JsonPropertyName("n")]
        public string? Name { get; set; }
    }

    public abstract class RelationalModelBuilderFixture : ModelBuilderFixtureBase;

    public abstract class TestTableBuilder<TEntity>
        where TEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestTableBuilder<TEntity> ExcludeFromMigrations(bool excluded = true);

        public abstract TestCheckConstraintBuilder HasCheckConstraint(
            string name,
            string? sql);

        public abstract TestTriggerBuilder HasTrigger(string name);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression);

        public abstract ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TEntity, object?>> foreignKeyExpression);

        public abstract ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames);
    }

    public class GenericTestTableBuilder<TEntity>(TableBuilder<TEntity> tableBuilder)
        : TestTableBuilder<TEntity>, IInfrastructure<TableBuilder<TEntity>>
        where TEntity : class
    {
        private TableBuilder<TEntity> TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        TableBuilder<TEntity> IInfrastructure<TableBuilder<TEntity>>.Instance
            => TableBuilder;

        protected virtual TestTableBuilder<TEntity> Wrap(TableBuilder<TEntity> tableBuilder)
            => new GenericTestTableBuilder<TEntity>(tableBuilder);

        public override TestTableBuilder<TEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestCheckConstraintBuilder HasCheckConstraint(string name, string? sql)
            => new(TableBuilder.HasCheckConstraint(name, sql));

        public override TestTriggerBuilder HasTrigger(string name)
            => new NonGenericTestTriggerBuilder(TableBuilder.HasTrigger(name));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new GenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyExpression));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(foreignKeyExpression);

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public class NonGenericTestTableBuilder<TEntity>(TableBuilder tableBuilder) : TestTableBuilder<TEntity>, IInfrastructure<TableBuilder>
        where TEntity : class
    {
        private TableBuilder TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        TableBuilder IInfrastructure<TableBuilder>.Instance
            => TableBuilder;

        protected virtual TestTableBuilder<TEntity> Wrap(TableBuilder tableBuilder)
            => new NonGenericTestTableBuilder<TEntity>(tableBuilder);

        public override TestTableBuilder<TEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestCheckConstraintBuilder HasCheckConstraint(string name, string? sql)
            => new(TableBuilder.HasCheckConstraint(name, sql));

        public override TestTriggerBuilder HasTrigger(string name)
            => new NonGenericTestTriggerBuilder(TableBuilder.HasTrigger(name));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new GenericTestColumnBuilder<TProperty>(TableBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(
                foreignKeyExpression.GetMemberAccessList().Select(p => p.GetSimpleMemberName()).ToArray());

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public abstract class TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> ExcludeFromMigrations(bool excluded = true);

        public abstract TestCheckConstraintBuilder HasCheckConstraint(
            string name,
            string? sql);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TDependentEntity, TProperty>> propertyExpression);

        public abstract ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TDependentEntity, object?>> foreignKeyExpression);

        public abstract ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames);
    }

    public class GenericTestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>(
        OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> tableBuilder) :
        TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>,
        IInfrastructure<OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>
            IInfrastructure<OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>>.Instance
            => TableBuilder;

        protected virtual TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> tableBuilder)
            => new GenericTestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestCheckConstraintBuilder HasCheckConstraint(string name, string? sql)
            => new(TableBuilder.HasCheckConstraint(name, sql));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyExpression));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TDependentEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(foreignKeyExpression);

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public class NonGenericTestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>(OwnedNavigationTableBuilder tableBuilder) :
        TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>,
        IInfrastructure<OwnedNavigationTableBuilder>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationTableBuilder TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        OwnedNavigationTableBuilder IInfrastructure<OwnedNavigationTableBuilder>.Instance
            => TableBuilder;

        protected virtual TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> Wrap(OwnedNavigationTableBuilder tableBuilder)
            => new NonGenericTestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestOwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestCheckConstraintBuilder HasCheckConstraint(string name, string? sql)
            => new(TableBuilder.HasCheckConstraint(name, sql));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestColumnBuilder<TProperty>(TableBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TDependentEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(
                foreignKeyExpression.GetMemberAccessList().Select(p => p.GetSimpleMemberName()).ToArray());

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public abstract class TestSplitTableBuilder<TEntity>
        where TEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestSplitTableBuilder<TEntity> ExcludeFromMigrations(bool excluded = true);

        public abstract TestSplitTableBuilder<TEntity> IsOptional(bool optional = true);

        public abstract TestTriggerBuilder HasTrigger(string name);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression);

        public abstract TestSplitTableBuilder<TEntity> HasAnnotation(
            string annotation,
            object? value);

        public abstract ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TEntity, object?>> foreignKeyExpression);

        public abstract ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames);
    }

    public class GenericTestSplitTableBuilder<TEntity>(SplitTableBuilder<TEntity> tableBuilder)
        : TestSplitTableBuilder<TEntity>, IInfrastructure<SplitTableBuilder<TEntity>>
        where TEntity : class
    {
        private SplitTableBuilder<TEntity> TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        SplitTableBuilder<TEntity> IInfrastructure<SplitTableBuilder<TEntity>>.Instance
            => TableBuilder;

        protected virtual TestSplitTableBuilder<TEntity> Wrap(SplitTableBuilder<TEntity> tableBuilder)
            => new GenericTestSplitTableBuilder<TEntity>(tableBuilder);

        public override TestSplitTableBuilder<TEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestSplitTableBuilder<TEntity> IsOptional(bool optional = true)
            => Wrap(TableBuilder.IsOptional(optional));

        public override TestTriggerBuilder HasTrigger(string name)
            => new NonGenericTestTriggerBuilder(TableBuilder.HasTrigger(name));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new GenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyExpression));

        public override TestSplitTableBuilder<TEntity> HasAnnotation(string annotation, object? value)
            => Wrap(TableBuilder.HasAnnotation(annotation, value));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(foreignKeyExpression);

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public class NonGenericTestSplitTableBuilder<TEntity>(SplitTableBuilder tableBuilder)
        : TestSplitTableBuilder<TEntity>, IInfrastructure<SplitTableBuilder>
        where TEntity : class
    {
        private SplitTableBuilder TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        SplitTableBuilder IInfrastructure<SplitTableBuilder>.Instance
            => TableBuilder;

        protected virtual TestSplitTableBuilder<TEntity> Wrap(SplitTableBuilder tableBuilder)
            => new NonGenericTestSplitTableBuilder<TEntity>(tableBuilder);

        public override TestSplitTableBuilder<TEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestSplitTableBuilder<TEntity> IsOptional(bool optional = true)
            => Wrap(TableBuilder.IsOptional(optional));

        public override TestTriggerBuilder HasTrigger(string name)
            => new NonGenericTestTriggerBuilder(TableBuilder.HasTrigger(name));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));

        public override TestSplitTableBuilder<TEntity> HasAnnotation(string annotation, object? value)
            => Wrap(TableBuilder.HasAnnotation(annotation, value));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(
                foreignKeyExpression.GetMemberAccessList().Select(p => p.GetSimpleMemberName()).ToArray());

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public abstract class TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> ExcludeFromMigrations(bool excluded = true);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TDependentEntity, TProperty>> propertyExpression);

        public abstract TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(
            string annotation,
            object? value);

        public abstract ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TDependentEntity, object?>> foreignKeyExpression);

        public abstract ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames);
    }

    public class GenericTestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>(
        OwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> tableBuilder) :
        TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>,
        IInfrastructure<OwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        OwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>
            IInfrastructure<OwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>>.Instance
            => TableBuilder;

        protected virtual TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> tableBuilder)
            => new GenericTestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyExpression));

        public override TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(string annotation, object? value)
            => Wrap(TableBuilder.HasAnnotation(annotation, value));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TDependentEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(foreignKeyExpression);

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public class NonGenericTestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>(
        OwnedNavigationSplitTableBuilder tableBuilder) :
        TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>,
        IInfrastructure<OwnedNavigationSplitTableBuilder>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationSplitTableBuilder TableBuilder { get; } = tableBuilder;

        public override string? Name
            => TableBuilder.Name;

        public override string? Schema
            => TableBuilder.Schema;

        OwnedNavigationSplitTableBuilder IInfrastructure<OwnedNavigationSplitTableBuilder>.Instance
            => TableBuilder;

        protected virtual TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationSplitTableBuilder tableBuilder)
            => new NonGenericTestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> ExcludeFromMigrations(bool excluded = true)
            => Wrap(TableBuilder.ExcludeFromMigrations(excluded));

        public override TestColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestColumnBuilder<TProperty>(TableBuilder.Property(propertyName));

        public override TestColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestColumnBuilder<TProperty>(TableBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));

        public override TestOwnedNavigationSplitTableBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(string annotation, object? value)
            => Wrap(TableBuilder.HasAnnotation(annotation, value));

        public override ForeignKeyConstraintBuilder ForeignKey(Expression<Func<TDependentEntity, object?>> foreignKeyExpression)
            => TableBuilder.ForeignKey(
                foreignKeyExpression.GetMemberAccessList().Select(p => p.GetSimpleMemberName()).ToArray());

        public override ForeignKeyConstraintBuilder ForeignKey(string principalEntityTypeName, params string[] propertyNames)
            => TableBuilder.ForeignKey(principalEntityTypeName, propertyNames);
    }

    public abstract class TestColumnBuilder<TProperty>
    {
        public abstract TestColumnBuilder<TProperty> HasColumnName(string? name);

        public abstract TestColumnBuilder<TProperty> HasAnnotation(
            string annotation,
            object? value);
    }

    public class GenericTestColumnBuilder<TProperty>(ColumnBuilder<TProperty> columnBuilder)
        : TestColumnBuilder<TProperty>, IInfrastructure<ColumnBuilder<TProperty>>
    {
        private ColumnBuilder<TProperty> ColumnBuilder { get; } = columnBuilder;

        ColumnBuilder<TProperty> IInfrastructure<ColumnBuilder<TProperty>>.Instance
            => ColumnBuilder;

        protected virtual TestColumnBuilder<TProperty> Wrap(ColumnBuilder<TProperty> columnBuilder)
            => new GenericTestColumnBuilder<TProperty>(columnBuilder);

        public override TestColumnBuilder<TProperty> HasColumnName(string? name)
            => Wrap(ColumnBuilder.HasColumnName(name));

        public override TestColumnBuilder<TProperty> HasAnnotation(
            string annotation,
            object? value)
            => Wrap(ColumnBuilder.HasAnnotation(annotation, value));
    }

    public class NonGenericTestColumnBuilder<TProperty>(ColumnBuilder tableBuilder)
        : TestColumnBuilder<TProperty>, IInfrastructure<ColumnBuilder>
    {
        private ColumnBuilder ColumnBuilder { get; } = tableBuilder;

        ColumnBuilder IInfrastructure<ColumnBuilder>.Instance
            => ColumnBuilder;

        protected virtual TestColumnBuilder<TProperty> Wrap(ColumnBuilder tableBuilder)
            => new NonGenericTestColumnBuilder<TProperty>(tableBuilder);

        public override TestColumnBuilder<TProperty> HasColumnName(string? name)
            => Wrap(ColumnBuilder.HasColumnName(name));

        public override TestColumnBuilder<TProperty> HasAnnotation(
            string annotation,
            object? value)
            => Wrap(ColumnBuilder.HasAnnotation(annotation, value));
    }

    public abstract class TestViewBuilder<TEntity>
        where TEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression);
    }

    public class GenericTestViewBuilder<TEntity>(ViewBuilder<TEntity> tableBuilder)
        : TestViewBuilder<TEntity>, IInfrastructure<ViewBuilder<TEntity>>
        where TEntity : class
    {
        private ViewBuilder<TEntity> ViewBuilder { get; } = tableBuilder;

        public override string? Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        ViewBuilder<TEntity> IInfrastructure<ViewBuilder<TEntity>>.Instance
            => ViewBuilder;

        protected virtual TestViewBuilder<TEntity> Wrap(ViewBuilder<TEntity> tableBuilder)
            => new GenericTestViewBuilder<TEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new GenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyExpression));
    }

    public class NonGenericTestViewBuilder<TEntity>(ViewBuilder tableBuilder) : TestViewBuilder<TEntity>, IInfrastructure<ViewBuilder>
        where TEntity : class
    {
        private ViewBuilder ViewBuilder { get; } = tableBuilder;

        public override string? Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        ViewBuilder IInfrastructure<ViewBuilder>.Instance
            => ViewBuilder;

        protected virtual TestViewBuilder<TEntity> Wrap(ViewBuilder tableBuilder)
            => new NonGenericTestViewBuilder<TEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new GenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));
    }

    public abstract class TestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression);
    }

    public class GenericTestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>(
        OwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity> tableBuilder) :
        TestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>,
        IInfrastructure<OwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity> ViewBuilder { get; } = tableBuilder;

        public override string? Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        OwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>
            IInfrastructure<OwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>>.Instance
            => ViewBuilder;

        protected virtual TestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity> tableBuilder)
            => new GenericTestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));
    }

    public class NonGenericTestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>(OwnedNavigationViewBuilder tableBuilder) :
        TestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>,
        IInfrastructure<OwnedNavigationViewBuilder>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationViewBuilder ViewBuilder { get; } = tableBuilder;

        public override string? Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        OwnedNavigationViewBuilder IInfrastructure<OwnedNavigationViewBuilder>.Instance
            => ViewBuilder;

        protected virtual TestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity> Wrap(OwnedNavigationViewBuilder tableBuilder)
            => new NonGenericTestOwnedNavigationViewBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));
    }

    public abstract class TestSplitViewBuilder<TEntity>
        where TEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression);

        public abstract TestSplitViewBuilder<TEntity> HasAnnotation(
            string annotation,
            object? value);
    }

    public class GenericTestSplitViewBuilder<TEntity>(SplitViewBuilder<TEntity> tableBuilder)
        : TestSplitViewBuilder<TEntity>, IInfrastructure<SplitViewBuilder<TEntity>>
        where TEntity : class
    {
        private SplitViewBuilder<TEntity> ViewBuilder { get; } = tableBuilder;

        public override string? Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        SplitViewBuilder<TEntity> IInfrastructure<SplitViewBuilder<TEntity>>.Instance
            => ViewBuilder;

        protected virtual TestSplitViewBuilder<TEntity> Wrap(SplitViewBuilder<TEntity> tableBuilder)
            => new GenericTestSplitViewBuilder<TEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new GenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyExpression));

        public override TestSplitViewBuilder<TEntity> HasAnnotation(string annotation, object? value)
            => Wrap(ViewBuilder.HasAnnotation(annotation, value));
    }

    public class NonGenericTestSplitViewBuilder<TEntity>(SplitViewBuilder tableBuilder)
        : TestSplitViewBuilder<TEntity>, IInfrastructure<SplitViewBuilder>
        where TEntity : class
    {
        private SplitViewBuilder ViewBuilder { get; } = tableBuilder;

        public override string? Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        SplitViewBuilder IInfrastructure<SplitViewBuilder>.Instance
            => ViewBuilder;

        protected virtual TestSplitViewBuilder<TEntity> Wrap(SplitViewBuilder tableBuilder)
            => new NonGenericTestSplitViewBuilder<TEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));

        public override TestSplitViewBuilder<TEntity> HasAnnotation(string annotation, object? value)
            => Wrap(ViewBuilder.HasAnnotation(annotation, value));
    }

    public abstract class TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        public abstract string? Name { get; }

        public abstract string? Schema { get; }

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName);

        public abstract TestViewColumnBuilder<TProperty> Property<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression);

        public abstract TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(
            string annotation,
            object? value);
    }

    public class GenericTestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>(
        OwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> tableBuilder) :
        TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>,
        IInfrastructure<OwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> ViewBuilder { get; } = tableBuilder;

        public override string? Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        OwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>
            IInfrastructure<OwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>>.Instance
            => ViewBuilder;

        protected virtual TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> tableBuilder)
            => new GenericTestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));

        public override TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(string annotation, object? value)
            => Wrap(ViewBuilder.HasAnnotation(annotation, value));
    }

    public class NonGenericTestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>(OwnedNavigationSplitViewBuilder tableBuilder)
        : TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>,
            IInfrastructure<OwnedNavigationSplitViewBuilder>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationSplitViewBuilder ViewBuilder { get; } = tableBuilder;

        public override string Name
            => ViewBuilder.Name;

        public override string? Schema
            => ViewBuilder.Schema;

        OwnedNavigationSplitViewBuilder IInfrastructure<OwnedNavigationSplitViewBuilder>.Instance
            => ViewBuilder;

        protected virtual TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationSplitViewBuilder tableBuilder)
            => new NonGenericTestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity>(tableBuilder);

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(string propertyName)
            => new NonGenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property(propertyName));

        public override TestViewColumnBuilder<TProperty> Property<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => new GenericTestViewColumnBuilder<TProperty>(ViewBuilder.Property<TProperty>(propertyExpression.GetPropertyAccess().Name));

        public override TestOwnedNavigationSplitViewBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(string annotation, object? value)
            => Wrap(ViewBuilder.HasAnnotation(annotation, value));
    }

    public abstract class TestViewColumnBuilder<TProperty>
    {
        public abstract TestViewColumnBuilder<TProperty> HasColumnName(string? name);

        public abstract TestViewColumnBuilder<TProperty> HasAnnotation(
            string annotation,
            object? value);
    }

    public class GenericTestViewColumnBuilder<TProperty>(ViewColumnBuilder<TProperty> columnBuilder)
        : TestViewColumnBuilder<TProperty>, IInfrastructure<ViewColumnBuilder<TProperty>>
    {
        private ViewColumnBuilder<TProperty> ViewColumnBuilder { get; } = columnBuilder;

        ViewColumnBuilder<TProperty> IInfrastructure<ViewColumnBuilder<TProperty>>.Instance
            => ViewColumnBuilder;

        protected virtual TestViewColumnBuilder<TProperty> Wrap(ViewColumnBuilder<TProperty> columnBuilder)
            => new GenericTestViewColumnBuilder<TProperty>(columnBuilder);

        public override TestViewColumnBuilder<TProperty> HasColumnName(string? name)
            => Wrap(ViewColumnBuilder.HasColumnName(name));

        public override TestViewColumnBuilder<TProperty> HasAnnotation(
            string annotation,
            object? value)
            => Wrap(ViewColumnBuilder.HasAnnotation(annotation, value));
    }

    public class NonGenericTestViewColumnBuilder<TProperty>(ViewColumnBuilder tableBuilder)
        : TestViewColumnBuilder<TProperty>, IInfrastructure<ViewColumnBuilder>
    {
        private ViewColumnBuilder ViewColumnBuilder { get; } = tableBuilder;

        ViewColumnBuilder IInfrastructure<ViewColumnBuilder>.Instance
            => ViewColumnBuilder;

        protected virtual TestViewColumnBuilder<TProperty> Wrap(ViewColumnBuilder viewColumnBuilder)
            => new NonGenericTestViewColumnBuilder<TProperty>(viewColumnBuilder);

        public override TestViewColumnBuilder<TProperty> HasColumnName(string? name)
            => Wrap(ViewColumnBuilder.HasColumnName(name));

        public override TestViewColumnBuilder<TProperty> HasAnnotation(
            string annotation,
            object? value)
            => Wrap(ViewColumnBuilder.HasAnnotation(annotation, value));
    }

    public abstract class TestStoredProcedureBuilder<TEntity>
        where TEntity : class
    {
        public abstract TestStoredProcedureBuilder<TEntity> HasParameter(
            string propertyName);

        public abstract TestStoredProcedureBuilder<TEntity> HasParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression);

        public abstract TestStoredProcedureBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            where TDerivedEntity : class, TEntity;

        public abstract TestStoredProcedureBuilder<TEntity> HasParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            where TDerivedEntity : class, TEntity;

        public abstract TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter(
            string propertyName);

        public abstract TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression);

        public abstract TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            where TDerivedEntity : class, TEntity;

        public abstract TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            where TDerivedEntity : class, TEntity;

        public abstract TestStoredProcedureBuilder<TEntity> HasRowsAffectedParameter();

        public abstract TestStoredProcedureBuilder<TEntity> HasRowsAffectedParameter(
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasResultColumn(
            string propertyName);

        public abstract TestStoredProcedureBuilder<TEntity> HasResultColumn(
            string propertyName,
            Action<TestStoredProcedureResultColumnBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasResultColumn<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression);

        public abstract TestStoredProcedureBuilder<TEntity> HasResultColumn<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasResultColumn<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            where TDerivedEntity : class, TEntity;

        public abstract TestStoredProcedureBuilder<TEntity> HasResultColumn<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            where TDerivedEntity : class, TEntity;

        public abstract TestStoredProcedureBuilder<TEntity> HasRowsAffectedResultColumn();

        public abstract TestStoredProcedureBuilder<TEntity> HasRowsAffectedResultColumn(
            Action<TestStoredProcedureResultColumnBuilder> buildAction);

        public abstract TestStoredProcedureBuilder<TEntity> HasRowsAffectedReturnValue(bool rowsAffectedReturned = true);

        public abstract TestStoredProcedureBuilder<TEntity> HasAnnotation(string annotation, object? value);
    }

    public class GenericTestStoredProcedureBuilder<TEntity>(StoredProcedureBuilder<TEntity> storedProcedureBuilder)
        : TestStoredProcedureBuilder<TEntity>, IInfrastructure<StoredProcedureBuilder<TEntity>>
        where TEntity : class
    {
        private StoredProcedureBuilder<TEntity> StoredProcedureBuilder { get; } = storedProcedureBuilder;

        StoredProcedureBuilder<TEntity> IInfrastructure<StoredProcedureBuilder<TEntity>>.Instance
            => StoredProcedureBuilder;

        protected virtual TestStoredProcedureBuilder<TEntity> Wrap(StoredProcedureBuilder<TEntity> storedProcedureBuilder)
            => new GenericTestStoredProcedureBuilder<TEntity>(storedProcedureBuilder);

        public override TestStoredProcedureBuilder<TEntity> HasParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName));

        public override TestStoredProcedureBuilder<TEntity> HasParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasParameter<TProperty>(propertyExpression));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasParameter<TProperty>(
                    propertyExpression, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyExpression));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyExpression, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyName));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter<TProperty>(propertyExpression));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter<TProperty>(
                    propertyExpression, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyExpression));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyExpression, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedParameter()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter());

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedParameter(
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter(s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn(
            string propertyName,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasResultColumn<TProperty>(propertyExpression));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasResultColumn<TProperty>(
                    propertyExpression, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyExpression));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasResultColumn(
                    propertyExpression, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedResultColumn()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn());

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedResultColumn(
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn(s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedReturnValue(bool rowsAffectedReturned)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedReturnValue(rowsAffectedReturned));

        public override TestStoredProcedureBuilder<TEntity> HasAnnotation(string annotation, object? value)
            => Wrap(StoredProcedureBuilder.HasAnnotation(annotation, value));
    }

    public class NonGenericTestStoredProcedureBuilder<TEntity>(StoredProcedureBuilder storedProcedureBuilder)
        : TestStoredProcedureBuilder<TEntity>, IInfrastructure<StoredProcedureBuilder>
        where TEntity : class
    {
        private StoredProcedureBuilder StoredProcedureBuilder { get; } = storedProcedureBuilder;

        StoredProcedureBuilder IInfrastructure<StoredProcedureBuilder>.Instance
            => StoredProcedureBuilder;

        protected virtual TestStoredProcedureBuilder<TEntity> Wrap(StoredProcedureBuilder storedProcedureBuilder)
            => new NonGenericTestStoredProcedureBuilder<TEntity>(storedProcedureBuilder);

        public override TestStoredProcedureBuilder<TEntity> HasParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName));

        public override TestStoredProcedureBuilder<TEntity> HasParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyExpression.GetMemberAccess().Name));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasParameter(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyExpression.GetMemberAccess().Name));

        public override TestStoredProcedureBuilder<TEntity> HasParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasParameter(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyName));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyExpression.GetMemberAccess().Name));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyExpression.GetMemberAccess().Name));

        public override TestStoredProcedureBuilder<TEntity> HasOriginalValueParameter<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedParameter()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter());

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedParameter(
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter(s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn(
            string propertyName,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyExpression.GetMemberAccess().Name));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasResultColumn(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyExpression.GetMemberAccess().Name));

        public override TestStoredProcedureBuilder<TEntity> HasResultColumn<TDerivedEntity, TProperty>(
            Expression<Func<TDerivedEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasResultColumn(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedResultColumn()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn());

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedResultColumn(
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn(s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestStoredProcedureBuilder<TEntity> HasRowsAffectedReturnValue(bool rowsAffectedReturned)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedReturnValue(rowsAffectedReturned));

        public override TestStoredProcedureBuilder<TEntity> HasAnnotation(string annotation, object? value)
            => Wrap(StoredProcedureBuilder.HasAnnotation(annotation, value));
    }

    public abstract class TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter(
            string propertyName);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter(
            string propertyName);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedParameter();

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedParameter(
            Action<TestStoredProcedureParameterBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn(
            string propertyName);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn(
            string propertyName,
            Action<TestStoredProcedureResultColumnBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedResultColumn();

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedResultColumn(
            Action<TestStoredProcedureResultColumnBuilder> buildAction);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>
            HasRowsAffectedReturnValue(bool rowsAffectedReturned = true);

        public abstract TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(
            string annotation,
            object? value);
    }

    public class GenericTestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>(
        OwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> storedProcedureBuilder)
        : TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>,
            IInfrastructure<OwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> StoredProcedureBuilder { get; } =
            storedProcedureBuilder;

        OwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>
            IInfrastructure<OwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>>.Instance
            => StoredProcedureBuilder;

        protected virtual TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> storedProcedureBuilder)
            => new GenericTestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>(storedProcedureBuilder);

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyExpression));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyExpression, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyName));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyExpression));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyExpression, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedParameter()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter());

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedParameter(
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter(s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn(
            string propertyName,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyExpression));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasResultColumn(
                    propertyExpression, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedResultColumn()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn());

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedResultColumn(
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn(s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedReturnValue(
            bool rowsAffectedReturned)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedReturnValue(rowsAffectedReturned));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(
            string annotation,
            object? value)
            => Wrap(StoredProcedureBuilder.HasAnnotation(annotation, value));
    }

    public class NonGenericTestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>(
        OwnedNavigationStoredProcedureBuilder storedProcedureBuilder)
        : TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>,
            IInfrastructure<OwnedNavigationStoredProcedureBuilder>
        where TOwnerEntity : class
        where TDependentEntity : class
    {
        private OwnedNavigationStoredProcedureBuilder StoredProcedureBuilder { get; } = storedProcedureBuilder;

        OwnedNavigationStoredProcedureBuilder IInfrastructure<OwnedNavigationStoredProcedureBuilder>.Instance
            => StoredProcedureBuilder;

        protected virtual TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> Wrap(
            OwnedNavigationStoredProcedureBuilder storedProcedureBuilder)
            => new NonGenericTestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity>(storedProcedureBuilder);

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasParameter(propertyExpression.GetMemberAccess().Name));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasParameter(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyName));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter(
            string propertyName,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyName, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasOriginalValueParameter(propertyExpression.GetMemberAccess().Name));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasOriginalValueParameter<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasOriginalValueParameter(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedParameter()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter());

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedParameter(
            Action<TestStoredProcedureParameterBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedParameter(s => buildAction(new TestStoredProcedureParameterBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn(
            string propertyName)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn(
            string propertyName,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyName, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression)
            => Wrap(StoredProcedureBuilder.HasResultColumn(propertyExpression.GetMemberAccess().Name));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasResultColumn<TProperty>(
            Expression<Func<TDependentEntity, TProperty>> propertyExpression,
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(
                StoredProcedureBuilder.HasResultColumn(
                    propertyExpression.GetMemberAccess().Name, s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedResultColumn()
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn());

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedResultColumn(
            Action<TestStoredProcedureResultColumnBuilder> buildAction)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedResultColumn(s => buildAction(new TestStoredProcedureResultColumnBuilder(s))));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasRowsAffectedReturnValue(
            bool rowsAffectedReturned)
            => Wrap(StoredProcedureBuilder.HasRowsAffectedReturnValue(rowsAffectedReturned));

        public override TestOwnedNavigationStoredProcedureBuilder<TOwnerEntity, TDependentEntity> HasAnnotation(
            string annotation,
            object? value)
            => Wrap(StoredProcedureBuilder.HasAnnotation(annotation, value));
    }

    public class TestStoredProcedureParameterBuilder(StoredProcedureParameterBuilder storedProcedureParameterBuilder)
        : IInfrastructure<StoredProcedureParameterBuilder>
    {
        private StoredProcedureParameterBuilder StoredProcedureParameterBuilder { get; } = storedProcedureParameterBuilder;

        StoredProcedureParameterBuilder IInfrastructure<StoredProcedureParameterBuilder>.Instance
            => StoredProcedureParameterBuilder;

        protected virtual TestStoredProcedureParameterBuilder Wrap(StoredProcedureParameterBuilder storedProcedureParameterBuilder)
            => new(storedProcedureParameterBuilder);

        public virtual TestStoredProcedureParameterBuilder HasName(string name)
            => Wrap(StoredProcedureParameterBuilder.HasName(name));

        public virtual TestStoredProcedureParameterBuilder IsOutput()
            => Wrap(StoredProcedureParameterBuilder.IsOutput());

        public virtual TestStoredProcedureParameterBuilder IsInputOutput()
            => Wrap(StoredProcedureParameterBuilder.IsInputOutput());

        public virtual TestStoredProcedureParameterBuilder HasAnnotation(
            string annotation,
            object? value)
            => Wrap(StoredProcedureParameterBuilder.HasAnnotation(annotation, value));
    }

    public class TestStoredProcedureResultColumnBuilder(StoredProcedureResultColumnBuilder storedProcedureResultColumnBuilder)
        : IInfrastructure<StoredProcedureResultColumnBuilder>
    {
        private StoredProcedureResultColumnBuilder StoredProcedureResultColumnBuilder { get; } = storedProcedureResultColumnBuilder;

        StoredProcedureResultColumnBuilder IInfrastructure<StoredProcedureResultColumnBuilder>.Instance
            => StoredProcedureResultColumnBuilder;

        protected virtual TestStoredProcedureResultColumnBuilder Wrap(StoredProcedureResultColumnBuilder storedProcedureResultColumnBuilder)
            => new(storedProcedureResultColumnBuilder);

        public virtual TestStoredProcedureResultColumnBuilder HasName(string name)
            => Wrap(StoredProcedureResultColumnBuilder.HasName(name));

        public virtual TestStoredProcedureResultColumnBuilder HasAnnotation(
            string annotation,
            object? value)
            => Wrap(StoredProcedureResultColumnBuilder.HasAnnotation(annotation, value));
    }

    public abstract class TestTableValuedFunctionBuilder<TEntity>(IMutableDbFunction function) : DbFunctionBuilderBase(function)
        where TEntity : class
    {
        public new abstract TestTableValuedFunctionBuilder<TEntity> HasName(string name);

        public new abstract TestTableValuedFunctionBuilder<TEntity> HasSchema(string? schema);

        public abstract TestTableValuedFunctionBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression);

        public abstract TestTableValuedFunctionBuilder<TEntity> HasParameter<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Action<DbFunctionParameterBuilder> buildAction);
    }

    public abstract class TestTriggerBuilder
    {
        public abstract TestTriggerBuilder HasDatabaseName(string name);
        public abstract TestTriggerBuilder HasAnnotation(string annotation, object? value);
    }

    public class NonGenericTestTriggerBuilder(TableTriggerBuilder triggerBuilder) : TestTriggerBuilder, IInfrastructure<TableTriggerBuilder>
    {
        private TableTriggerBuilder TriggerBuilder { get; } = triggerBuilder;

        TableTriggerBuilder IInfrastructure<TableTriggerBuilder>.Instance
            => TriggerBuilder;

        protected virtual TestTriggerBuilder Wrap(TableTriggerBuilder checkConstraintBuilder)
            => new NonGenericTestTriggerBuilder(checkConstraintBuilder);

        public override TestTriggerBuilder HasDatabaseName(string name)
            => Wrap(TriggerBuilder.HasDatabaseName(name));

        public override TestTriggerBuilder HasAnnotation(string annotation, object? value)
            => Wrap(TriggerBuilder.HasAnnotation(annotation, value));
    }

    public class TestCheckConstraintBuilder(CheckConstraintBuilder checkConstraintBuilder) : IInfrastructure<CheckConstraintBuilder>
    {
        private CheckConstraintBuilder CheckConstraintBuilder { get; } = checkConstraintBuilder;

        CheckConstraintBuilder IInfrastructure<CheckConstraintBuilder>.Instance
            => CheckConstraintBuilder;

        protected virtual TestCheckConstraintBuilder Wrap(CheckConstraintBuilder checkConstraintBuilder)
            => new(checkConstraintBuilder);

        public virtual TestCheckConstraintBuilder HasName(string name)
            => Wrap(CheckConstraintBuilder.HasName(name));

        public virtual TestCheckConstraintBuilder HasAnnotation(string annotation, object? value)
            => Wrap(CheckConstraintBuilder.HasAnnotation(annotation, value));
    }
}
