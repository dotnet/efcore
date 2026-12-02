// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using NameSpace1;
using UniqueConstraint = Microsoft.EntityFrameworkCore.Metadata.Internal.UniqueConstraint;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Metadata
{
    public class RelationalModelTest
    {
        [Fact]
        public void GetForeignKey_supports_legacy_scalar_property_names_containing_dots()
        {
            var modelBuilder = new ModelBuilder();
            var principal = modelBuilder.Entity("Principal").Metadata;
            var principalProperty = principal.AddProperty("Legacy.Principal", typeof(int));
            var key = principal.AddKey(principalProperty);
            var dependent = modelBuilder.Entity("Dependent").Metadata;
            var dependentProperty = dependent.AddProperty("Legacy.Dependent", typeof(int));
            var foreignKey = dependent.AddForeignKey([dependentProperty], key, principal);

            Assert.Same(
                foreignKey,
                RelationalModel.GetForeignKey(
                    (IModel)modelBuilder.Model, "Dependent", ["Legacy.Dependent"], "Principal", ["Legacy.Principal"]));
        }

        [Fact]
        public void GetForeignKey_distinguishes_dotted_scalar_names_from_complex_property_paths()
        {
            var modelBuilder = new ModelBuilder();
            var principalBuilder = modelBuilder.Entity<CollisionPrincipal>();
            principalBuilder.ComplexProperty(e => e.Legacy).Property(e => e.Value);
            var principal = principalBuilder.Metadata;
            var scalarPrincipal = principal.AddProperty("Legacy.Value", typeof(int));
            var complexPrincipal = principal.FindComplexProperty("Legacy")!.ComplexType.FindProperty("Value")!;
            var scalarKey = principal.AddKey(scalarPrincipal);
            var complexKey = principal.AddKey(complexPrincipal);

            var dependentBuilder = modelBuilder.Entity<CollisionDependent>();
            dependentBuilder.ComplexProperty(e => e.Legacy).Property(e => e.Value);
            var dependent = dependentBuilder.Metadata;
            var scalarDependent = dependent.AddProperty("Legacy.Value", typeof(int));
            var complexDependent = dependent.FindComplexProperty("Legacy")!.ComplexType.FindProperty("Value")!;
            var scalarForeignKey = dependent.AddForeignKey([scalarDependent], scalarKey, principal);
            var complexForeignKey = dependent.AddForeignKey([complexDependent], complexKey, principal);

            var model = (IModel)modelBuilder.Model;
            Assert.Same(
                scalarForeignKey,
                RelationalModel.GetForeignKey(model, dependent.Name, ["Legacy.Value"], principal.Name, ["Legacy.Value"]));
            Assert.Same(
                complexForeignKey,
                RelationalModel.GetForeignKey(model, dependent.Name, [new[] { "Legacy", "Value" }], principal.Name, [new[] { "Legacy", "Value" }]));
            Assert.Same(
                scalarForeignKey,
                RelationalModel.GetForeignKey(model, dependent.Name, [new[] { "Legacy.Value" }], principal.Name, [new[] { "Legacy.Value" }]));
        }

        private class CollisionPrincipal
        {
            public CollisionValue Legacy { get; set; } = null!;
        }

        private class CollisionDependent
        {
            public CollisionValue Legacy { get; set; } = null!;
        }

        private class CollisionValue
        {
            public int Value { get; set; }
        }

        [Theory, InlineData(false), InlineData(true)]
        public void Ignoring_complex_foreign_key_property_removes_its_index(bool explicitIndex)
        {
            var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
            modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
            var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
            dependent.ComplexProperty(e => e.Link);
            dependent.HasOne(e => e.Principal).WithMany().HasForeignKey("Link.Value");
            if (explicitIndex)
            {
                dependent.HasIndex("Link.Value");
            }

            var oldIndex = Assert.Single(dependent.Metadata.GetIndexes());
            Assert.Equal(nameof(ComplexForeignKeyValue.Value), Assert.Single(oldIndex.Properties).Name);

            dependent.Ignore(e => e.Link);

            var model = modelBuilder.FinalizeModel();
            var dependentType = model.FindEntityType(typeof(ComplexForeignKeyDependent))!;
            var foreignKey = Assert.Single(dependentType.GetForeignKeys());
            var index = Assert.Single(dependentType.GetIndexes());
            Assert.Equal(foreignKey.Properties, index.Properties);
        }

        [Fact]
        public void Ignoring_complex_foreign_key_property_removes_index_on_container()
        {
            var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
            modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
            var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
            dependent.ComplexProperty(e => e.Link, b => b.ToJson());
            dependent.HasOne(e => e.Principal).WithMany().HasForeignKey("Link.Value");
            dependent.HasIndex(e => e.Link);

            var complexProperty = dependent.Metadata.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!;
            Assert.Contains(dependent.Metadata.GetIndexes(), i => i.Properties.Contains(complexProperty));

            dependent.Ignore(e => e.Link);

            var model = modelBuilder.FinalizeModel();
            var dependentType = model.FindEntityType(typeof(ComplexForeignKeyDependent))!;
            var foreignKey = Assert.Single(dependentType.GetForeignKeys());
            var index = Assert.Single(dependentType.GetIndexes());
            Assert.Equal(foreignKey.Properties, index.Properties);
        }

        [Fact]
        public void Foreign_key_convention_creates_index_on_inherited_complex_property()
        {
            var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
            modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
            var baseEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedBase>();
            baseEntityType.HasKey(e => e.Id);
            baseEntityType.ComplexProperty(e => e.Link);
            var derivedEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedDerived>();
            derivedEntityType.HasOne<ComplexForeignKeyPrincipal>().WithMany().HasForeignKey("Link.Value");

            var index = Assert.Single(derivedEntityType.Metadata.GetDeclaredIndexes());
            Assert.Same(
                baseEntityType.Metadata.FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!
                    .ComplexType.FindProperty(nameof(ComplexForeignKeyValue.Value)),
                Assert.Single(index.Properties));
        }

        private class ComplexForeignKeyInheritedBase
        {
            public int Id { get; set; }
            public ComplexForeignKeyValue Link { get; set; } = null!;
        }

        private class ComplexForeignKeyInheritedDerived : ComplexForeignKeyInheritedBase
        {
        }

        private class ComplexForeignKeyPrincipal
        {
            public int Id { get; set; }
        }

        private class ComplexForeignKeyDependent
        {
            public int Id { get; set; }
            public ComplexForeignKeyValue Link { get; set; } = null!;
            public ComplexForeignKeyPrincipal? Principal { get; set; }
        }

        private class ComplexForeignKeyValue
        {
            public int? Value { get; set; }
        }

        [Fact]
        public void GetRelationalModel_throws_if_convention_has_not_run()
        {
            var modelBuilder = CreateConventionModelBuilder();

            Assert.Equal(
                CoreStrings.ModelNotFinalized("GetRelationalModel"),
                Assert.Throws<InvalidOperationException>(() => ((IModel)modelBuilder.Model).GetRelationalModel()).Message);
        }

        [Fact]
        public void GetRelationalModel_does_not_throw_if_relational_model_is_created_concurrently()
        {
            var model = new ConcurrentlyInitializedModel();
            var relationalModel = new RelationalModel(model);
            model.AddRuntimeAnnotation(
                RelationalAnnotationNames.RelationalModelFactory, (Func<IRelationalModel>)(() => relationalModel));

            Assert.Same(relationalModel, model.GetRelationalModel());
        }

        [Fact]
        public void Can_sort_multiple_column_mappings_with_default_comparers()
        {
            var model = CreateTestModel(mapToTables: true, mapToSprocs: true, mapping: Mapping.TPC);
            var property = model.Model.FindEntityType(typeof(AbstractBase))!.FindProperty(nameof(AbstractBase.Id))!;
            var mappings = property.GetTableColumnMappings().Cast<ColumnMapping>().ToArray();

            Assert.True(mappings.Length > 1);

            var reversed = mappings.Reverse().ToList();
            reversed.Sort();

            Assert.Equal(mappings, reversed);

            var sortedSet = new SortedSet<ColumnMappingBase>(mappings.Reverse());
            Assert.Equal(mappings, sortedSet);

            Assert.Equal(
                ((IColumnMappingBase)mappings[0]).CompareTo(mappings[1]),
                ((IComparable<ColumnMappingBase>)mappings[0]).CompareTo(mappings[1]));
        }

        [Fact]
        public void Can_sort_multiple_stored_procedure_parameter_mappings_with_default_comparers()
        {
            var model = CreateTestModel(mapToTables: true, mapToSprocs: true, mapping: Mapping.TPC);
            var mappings = model.Model.FindEntityType(typeof(Order))!
                .GetInsertStoredProcedureMappings().Single().ParameterMappings.ToArray();

            Assert.True(mappings.Length > 1);

            var reversed = mappings.Reverse().ToList();
            reversed.Sort();

            Assert.Equal(mappings, reversed);

            var sortedSet = new SortedSet<IStoredProcedureParameterMapping>(mappings.Reverse());
            Assert.Equal(mappings, sortedSet);

            Assert.Equal(
                ((IColumnMappingBase)mappings[0]).CompareTo(mappings[1]),
                ((IComparable<IStoredProcedureParameterMapping>)mappings[0]).CompareTo(mappings[1]));
        }

        [Theory]
        [InlineData(DeleteBehavior.Cascade, ReferentialAction.Cascade)]
        [InlineData(DeleteBehavior.SetNull, ReferentialAction.SetNull)]
        [InlineData(DeleteBehavior.SetDefault, ReferentialAction.SetDefault)]
        [InlineData(DeleteBehavior.Restrict, ReferentialAction.Restrict)]
        [InlineData(DeleteBehavior.NoAction, ReferentialAction.NoAction)]
        [InlineData(DeleteBehavior.ClientSetNull, ReferentialAction.NoAction)]
        [InlineData(DeleteBehavior.ClientCascade, ReferentialAction.NoAction)]
        [InlineData(DeleteBehavior.ClientNoAction, ReferentialAction.NoAction)]
        [InlineData(DeleteBehavior.ClientSetDefault, ReferentialAction.NoAction)]
        public void ToReferentialAction_maps_DeleteBehavior_correctly(DeleteBehavior deleteBehavior, ReferentialAction expected)
            => Assert.Equal(expected, RelationalModel.ToReferentialAction(deleteBehavior));

        [Fact]
        public void Both_design_and_runtime_RelationalModels_are_built_for_external_model()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Ignore<OrderDetails>();
            modelBuilder.Ignore<DateDetails>();
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Address>();
            modelBuilder.Entity<Order>().ToTable(tb => tb.HasCheckConstraint("OrderCK", "[Id] > 0"));

            var options = FakeRelationalTestHelpers.Instance.CreateOptions((IModel)modelBuilder.Model);
            using var context = new DbContext(options);

            var designTimeModel = context.GetService<IDesignTimeModel>().Model;
            var runtimeModel = context.Model;
            Assert.NotSame(
                designTimeModel.FindRuntimeAnnotationValue(RelationalAnnotationNames.RelationalModelFactory),
                runtimeModel.FindRuntimeAnnotationValue(RelationalAnnotationNames.RelationalModelFactory));

            var designTimeRelationalModel = designTimeModel.GetRelationalModel();
            var runtimeRelationalModel = runtimeModel.GetRelationalModel();
            Assert.NotSame(designTimeRelationalModel, runtimeRelationalModel);

            Assert.Single(designTimeRelationalModel.Tables.Single().CheckConstraints);
            Assert.Empty(((Table)runtimeRelationalModel.Tables.Single()).CheckConstraints);
        }

        [Theory, InlineData(true, Mapping.TPH), InlineData(true, Mapping.TPT), InlineData(true, Mapping.TPC),
         InlineData(false, Mapping.TPH), InlineData(false, Mapping.TPT), InlineData(false, Mapping.TPC)]
        public void Can_use_relational_model_with_tables(bool useExplicitMapping, Mapping mapping)
        {
            var model = CreateTestModel(mapToTables: useExplicitMapping, mapping: mapping);

            Assert.Equal(11, model.Model.GetEntityTypes().Count());
            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 5,
                    Mapping.TPH => 3,
                    _ => 6
                }, model.Tables.Count());
            Assert.Empty(model.Views);
            Assert.True(model.Model.GetEntityTypes().All(et => !et.GetViewMappings().Any()));

            AssertDefaultMappings(model, mapping);
            AssertTables(model, mapping);
        }

        [Theory, InlineData(Mapping.TPH), InlineData(Mapping.TPT), InlineData(Mapping.TPC)]
        public void Can_use_relational_model_with_views(Mapping mapping)
        {
            var model = CreateTestModel(mapToTables: false, mapToViews: true, mapping: mapping);

            Assert.Equal(11, model.Model.GetEntityTypes().Count());
            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 5,
                    Mapping.TPH => 3,
                    _ => 6
                }, model.Views.Count());
            Assert.Empty(model.Tables);
            Assert.True(model.Model.GetEntityTypes().All(et => !et.GetTableMappings().Any()));

            AssertDefaultMappings(model, mapping);
            AssertViews(model, mapping);
        }

        [Theory, InlineData(true, Mapping.TPH), InlineData(true, Mapping.TPT), InlineData(true, Mapping.TPC),
         InlineData(false, Mapping.TPH), InlineData(false, Mapping.TPT), InlineData(false, Mapping.TPC)]
        public void Can_use_relational_model_with_sprocs(bool mapToTables, Mapping mapping)
        {
            var model = CreateTestModel(mapToTables: mapToTables, mapToSprocs: true, mapping: mapping);

            Assert.Equal(11, model.Model.GetEntityTypes().Count());
            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 5,
                    Mapping.TPH => 3,
                    _ => 6
                }, model.Tables.Count());

            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 24,
                    Mapping.TPH => 18,
                    _ => 27
                }, model.StoredProcedures.Count());

            Assert.Empty(model.Views);
            Assert.True(model.Model.GetEntityTypes().All(et => !et.GetViewMappings().Any()));

            AssertDefaultMappings(model, mapping);
            AssertTables(model, mapping);
            AssertSprocs(model, mapping, mappedToTables: true);
        }

        [Theory(Skip = "#28703"), InlineData(Mapping.TPH), InlineData(Mapping.TPT), InlineData(Mapping.TPC)]
        public void Can_use_relational_model_with_sprocs_and_views(Mapping mapping)
        {
            var model = CreateTestModel(mapToViews: true, mapToSprocs: true, mapping: mapping);

            Assert.Equal(11, model.Model.GetEntityTypes().Count());

            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 5,
                    Mapping.TPH => 3,
                    _ => 6
                }, model.Views.Count());

            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 24,
                    Mapping.TPH => 18,
                    _ => 27
                }, model.StoredProcedures.Count());

            AssertDefaultMappings(model, mapping);
            AssertViews(model, mapping);
            AssertSprocs(model, mapping);
        }

        [Theory, InlineData(Mapping.TPH), InlineData(Mapping.TPT), InlineData(Mapping.TPC)]
        public void Can_use_relational_model_with_tables_and_views(Mapping mapping)
        {
            var model = CreateTestModel(mapToTables: true, mapToViews: true, mapping: mapping);

            Assert.Equal(11, model.Model.GetEntityTypes().Count());
            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 5,
                    Mapping.TPH => 3,
                    _ => 6
                }, model.Tables.Count());

            Assert.Equal(
                mapping switch
                {
                    Mapping.TPC => 5,
                    Mapping.TPH => 3,
                    _ => 6
                }, model.Views.Count());

            AssertDefaultMappings(model, mapping);
            AssertTables(model, mapping);
            AssertViews(model, mapping);
        }

        private static void AssertDefaultMappings(IRelationalModel model, Mapping mapping)
        {
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var orderMapping = orderType.GetDefaultMappings().Single();
            Assert.Null(orderMapping.IncludesDerivedTypes);
            Assert.Equal(
                [nameof(Order.Id), nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.OrderDate)],
                orderMapping.ColumnMappings.Select(m => m.Property.Name));

            var ordersTable = orderMapping.Table;
            Assert.Equal([nameof(Order), nameof(OrderDetails)], ordersTable.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));
            Assert.Equal(
                [
                    nameof(OrderDetails.Active), nameof(Order.AlternateId),
                    nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Number),
                    nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Value), nameof(Order.CustomerId), nameof(Order.Id),
                    nameof(OrderDetails.OrderDate), nameof(OrderDetails.OrderId)
                ],
                ordersTable.Columns.Select(m => m.Name));
            Assert.Equal("Microsoft.EntityFrameworkCore.Metadata.RelationalModelTest+Order", ordersTable.Name);
            Assert.Null(ordersTable.Schema);

            var orderDate = orderType.FindProperty(nameof(Order.OrderDate))!;

            var orderDateMapping = orderDate.GetDefaultColumnMappings().Single();
            Assert.NotNull(orderDateMapping.TypeMapping);
            Assert.Equal("default_datetime_mapping", orderDateMapping.TypeMapping.StoreType);
            Assert.Same(orderMapping, orderDateMapping.TableMapping);

            var abstractBaseType = model.Model.FindEntityType(typeof(AbstractBase))!;
            var abstractCustomerType = model.Model.FindEntityType(typeof(AbstractCustomer))!;
            var customerType = model.Model.FindEntityType(typeof(Customer))!;
            var specialCustomerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;
            var extraSpecialCustomerType = model.Model.FindEntityType(typeof(ExtraSpecialCustomer))!;
            var orderDetailsOwnership = orderType.FindNavigation(nameof(Order.Details))!.ForeignKey;
            var orderDetailsType = orderDetailsOwnership.DeclaringEntityType;
            var orderDetailsTable = orderDetailsType.GetDefaultMappings().Single().Table;
            Assert.Same(ordersTable, orderDetailsTable);
            Assert.Empty(ordersTable.GetReferencingRowInternalForeignKeys(orderType));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersTable.Name),
                Assert.Throws<InvalidOperationException>(() => ordersTable.IsOptional(specialCustomerType)).Message);

            var orderDetailsDate = orderDetailsType.FindProperty(nameof(OrderDetails.OrderDate))!;
            var orderDateColumn = orderDateMapping.Column;
            Assert.Same(orderDateColumn, ordersTable.FindColumn("OrderDate"));
            Assert.Same(orderDateColumn, ordersTable.FindColumn(orderDate));
            Assert.Equal([orderDate, orderDetailsDate], orderDateColumn.PropertyMappings.Select(m => m.Property));
            Assert.Equal([orderDate, orderDetailsDate], orderDetailsTable.FindColumn("OrderDate")!.PropertyMappings.Select(m => m.Property));
            Assert.Equal("OrderDate", orderDateColumn.Name);
            Assert.Equal("default_datetime_mapping", orderDateColumn.StoreType);
            Assert.False(orderDateColumn.IsNullable);
            Assert.Same(ordersTable, orderDateColumn.Table);

            var customerTable = customerType.GetDefaultMappings().Last().Table;
            Assert.False(customerTable.IsOptional(customerType));
            if (mapping == Mapping.TPC)
            {
                Assert.Equal(
                    RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), customerTable.Name),
                    Assert.Throws<InvalidOperationException>(() => customerTable.IsOptional(specialCustomerType)).Message);
            }
            else
            {
                Assert.False(customerTable.IsOptional(specialCustomerType));
                Assert.False(customerTable.IsOptional(extraSpecialCustomerType));
            }

            if (mapping == Mapping.TPT)
            {
                Assert.Equal("Microsoft.EntityFrameworkCore.Metadata.RelationalModelTest+Customer", customerTable.Name);
                Assert.Null(customerTable.Schema);
                Assert.Equal(4, specialCustomerType.GetDefaultMappings().Count());
                Assert.Null(specialCustomerType.GetDefaultMappings().First().IsSplitEntityTypePrincipal);
                Assert.False(specialCustomerType.GetDefaultMappings().First().IncludesDerivedTypes);
                Assert.Null(specialCustomerType.GetDefaultMappings().Last().IsSplitEntityTypePrincipal);
                Assert.True(specialCustomerType.GetDefaultMappings().Last().IncludesDerivedTypes);

                var specialCustomerTable = specialCustomerType.GetDefaultMappings().Last().Table;
                Assert.Null(specialCustomerTable.Schema);
                Assert.Equal(7, specialCustomerTable.Columns.Count());

                Assert.Null(
                    specialCustomerTable.EntityTypeMappings.Single(m => m.TypeBase == specialCustomerType).IsSharedTablePrincipal);

                var specialtyColumn = specialCustomerTable.Columns.Single(c => c.Name == nameof(SpecialCustomer.Specialty));
                Assert.False(specialtyColumn.IsNullable);

                Assert.Null(customerType.FindDiscriminatorProperty());
                Assert.Equal("Customer", customerType.GetDiscriminatorValue());
                Assert.Null(specialCustomerType.FindDiscriminatorProperty());
                Assert.Equal("SpecialCustomer", specialCustomerType.GetDiscriminatorValue());
            }
            else
            {
                var specialCustomerTableMapping = specialCustomerType.GetDefaultMappings().Single();
                Assert.Null(specialCustomerTableMapping.IsSplitEntityTypePrincipal);
                var specialCustomerTable = specialCustomerTableMapping.Table;
                var specialtyColumn = specialCustomerTable.Columns.Single(c => c.Name == nameof(SpecialCustomer.Specialty));
                if (mapping == Mapping.TPH)
                {
                    var baseTable = abstractBaseType.GetDefaultMappings().Single().Table;
                    Assert.Equal("Microsoft.EntityFrameworkCore.Metadata.RelationalModelTest+AbstractBase", baseTable.Name);
                    Assert.Equal(baseTable.Name, customerTable.Name);
                    Assert.Equal(baseTable.Schema, customerTable.Schema);
                    Assert.True(specialCustomerTableMapping.IncludesDerivedTypes);
                    Assert.Same(customerTable, specialCustomerTable);

                    Assert.Equal(6, specialCustomerTable.EntityTypeMappings.Count());
                    Assert.All(specialCustomerTable.EntityTypeMappings, t => Assert.Null(t.IsSharedTablePrincipal));

                    Assert.Equal(14, specialCustomerTable.Columns.Count());

                    Assert.True(specialtyColumn.IsNullable);
                }
                else
                {
                    Assert.False(specialCustomerTableMapping.IncludesDerivedTypes);
                    Assert.NotSame(customerTable, specialCustomerTable);

                    Assert.Null(customerTable.EntityTypeMappings.Single().IsSharedTablePrincipal);
                    Assert.Equal(5, customerTable.Columns.Count());

                    Assert.Null(specialCustomerTable.EntityTypeMappings.Single().IsSharedTablePrincipal);

                    Assert.Equal(9, specialCustomerTable.Columns.Count());

                    Assert.False(specialtyColumn.IsNullable);
                }
            }
        }

        private static void AssertViews(IRelationalModel model, Mapping mapping)
        {
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var orderMapping = orderType.GetViewMappings().Single();
            Assert.Equal(orderType.GetViewMappings(), orderType.GetQueryMappings());
            Assert.Null(orderMapping.IncludesDerivedTypes);
            Assert.Equal(
                [nameof(Order.Id), nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.OrderDate)],
                orderMapping.ColumnMappings.Select(m => m.Property.Name));

            var ordersView = orderMapping.View;
            Assert.Same(ordersView, model.FindView(ordersView.Name, ordersView.Schema));
            Assert.Equal(
                [
                    nameof(Order), nameof(OrderDetails), "OrderDetails.BillingAddress#Address", "OrderDetails.ShippingAddress#Address"
                ],
                ordersView.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));
            Assert.Equal(
                [
                    nameof(Order.AlternateId),
                    nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Number),
                    nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Value),
                    nameof(Order.CustomerId),
                    "Details_Active",
                    "Details_BillingAddress_City",
                    "Details_BillingAddress_Street",
                    "Details_ShippingAddress_City",
                    "Details_ShippingAddress_Street",
                    nameof(Order.Id),
                    "OrderDate"
                ],
                ordersView.Columns.Select(m => m.Name));
            Assert.Equal("OrderView", ordersView.Name);
            Assert.Equal("viewSchema", ordersView.Schema);
            Assert.Null(ordersView.ViewDefinitionSql);

            var orderPk = orderType.FindPrimaryKey()!;

            var orderDate = orderType.FindProperty(nameof(Order.OrderDate))!;
            var orderDateMapping = orderDate.GetViewColumnMappings().Single();
            Assert.NotNull(orderDateMapping.TypeMapping);
            Assert.Equal("default_datetime_mapping", orderDateMapping.TypeMapping.StoreType);
            Assert.Same(orderMapping, orderDateMapping.ViewMapping);

            var abstractBaseType = model.Model.FindEntityType(typeof(AbstractBase))!;
            var abstractCustomerType = model.Model.FindEntityType(typeof(AbstractCustomer))!;
            var customerType = model.Model.FindEntityType(typeof(Customer))!;
            var specialCustomerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;
            var extraSpecialCustomerType = model.Model.FindEntityType(typeof(ExtraSpecialCustomer))!;
            var orderDetailsOwnership = orderType.FindNavigation(nameof(Order.Details))!.ForeignKey;
            var orderDetailsType = orderDetailsOwnership.DeclaringEntityType;
            Assert.Same(ordersView, orderDetailsType.GetViewMappings().Single().View);
            Assert.Equal(
                ordersView.GetReferencingRowInternalForeignKeys(orderType), ordersView.GetRowInternalForeignKeys(orderDetailsType));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersView.SchemaQualifiedName),
                Assert.Throws<InvalidOperationException>(() => ordersView.GetReferencingRowInternalForeignKeys(specialCustomerType))
                    .Message);
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersView.SchemaQualifiedName),
                Assert.Throws<InvalidOperationException>(() => ordersView.GetRowInternalForeignKeys(specialCustomerType)).Message);
            Assert.False(ordersView.IsOptional(orderType));
            Assert.True(ordersView.IsOptional(orderDetailsType));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersView.SchemaQualifiedName),
                Assert.Throws<InvalidOperationException>(() => ordersView.IsOptional(specialCustomerType)).Message);

            var orderDateColumn = orderDateMapping.Column;
            Assert.Same(orderDateColumn, ordersView.FindColumn("OrderDate"));
            Assert.Same(orderDateColumn, orderDate.FindColumn(StoreObjectIdentifier.View(ordersView.Name, ordersView.Schema)));
            Assert.Same(orderDateColumn, ordersView.FindColumn(orderDate));

            var orderDetailsDate = orderDetailsType.FindProperty(nameof(OrderDetails.OrderDate))!;
            Assert.Equal([orderDate, orderDetailsDate], orderDateColumn.PropertyMappings.Select(m => m.Property));
            Assert.Equal("OrderDate", orderDateColumn.Name);
            Assert.Equal("default_datetime_mapping", orderDateColumn.StoreType);
            Assert.False(orderDateColumn.IsNullable);
            Assert.Same(ordersView, orderDateColumn.Table);

            var customerView = customerType.GetViewMappings().Last().View;
            Assert.False(customerView.IsOptional(customerType));
            if (mapping == Mapping.TPC)
            {
                Assert.Equal(
                    RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), customerView.SchemaQualifiedName),
                    Assert.Throws<InvalidOperationException>(() => customerView.IsOptional(specialCustomerType)).Message);
            }
            else
            {
                Assert.False(customerView.IsOptional(specialCustomerType));
                Assert.False(customerView.IsOptional(extraSpecialCustomerType));
            }

            var baseTableName = mapping == Mapping.TPH
                ? abstractBaseType.GetTableName()
                : customerType.GetTableName();
            var mappedToTable = baseTableName != null;
            var ordersCustomerForeignKey = orderType.FindNavigation(nameof(Order.Customer))!.ForeignKey;
            Assert.Equal(
                mappedToTable && mapping != Mapping.TPC
                    ? "FK_Order_" + baseTableName + "_CustomerId"
                    : null, ordersCustomerForeignKey.GetConstraintName());
            Assert.Null(
                ordersCustomerForeignKey.GetConstraintName(
                    StoreObjectIdentifier.View(ordersView.Name, ordersView.Schema),
                    StoreObjectIdentifier.View(customerView.Name, customerView.Schema)));
            Assert.Equal(
                mappedToTable && mapping != Mapping.TPC
                    ? "FK_Order_" + baseTableName + "_CustomerId"
                    : null, ordersCustomerForeignKey.GetDefaultName());
            Assert.Null(
                ordersCustomerForeignKey.GetDefaultName(
                    StoreObjectIdentifier.View(ordersView.Name, ordersView.Schema),
                    StoreObjectIdentifier.View(customerView.Name, customerView.Schema)));

            var ordersCustomerIndex = orderType.FindIndex(ordersCustomerForeignKey.Properties)!;
            Assert.Equal(
                mappedToTable
                    ? "IX_Order_CustomerId"
                    : null, ordersCustomerIndex.GetDatabaseName());
            Assert.Null(
                ordersCustomerIndex.GetDatabaseName(
                    StoreObjectIdentifier.Table(ordersView.Name, ordersView.Schema)));
            Assert.Equal(
                mappedToTable
                    ? "IX_Order_CustomerId"
                    : null, ordersCustomerIndex.GetDefaultDatabaseName());
            Assert.Null(
                ordersCustomerIndex.GetDefaultDatabaseName(
                    StoreObjectIdentifier.Table(ordersView.Name, ordersView.Schema)));

            if (mappedToTable)
            {
                var specialtyCK = specialCustomerType.GetCheckConstraints().Single();
                Assert.Equal("Specialty", specialtyCK.Name);
                Assert.Null(
                    specialtyCK.GetName(
                        StoreObjectIdentifier.Table(ordersView.Name, ordersView.Schema)));
                Assert.Equal("Specialty", specialtyCK.GetDefaultName());
                Assert.Equal(
                    "Specialty", specialtyCK.GetDefaultName(
                        StoreObjectIdentifier.Table(ordersView.Name, ordersView.Schema)));
            }
            else
            {
                Assert.Empty(specialCustomerType.GetCheckConstraints());
            }

            Assert.Equal(
                mappedToTable
                    ? "PK_Order"
                    : null, orderPk.GetName());
            Assert.Null(
                orderPk.GetName(
                    StoreObjectIdentifier.Table(ordersView.Name, ordersView.Schema)));
            Assert.Equal(
                mappedToTable
                    ? "PK_Order"
                    : null, orderPk.GetDefaultName());
            Assert.Equal(
                "PK_OrderView", orderPk.GetDefaultName(
                    StoreObjectIdentifier.Table(ordersView.Name, ordersView.Schema)));

            if (mapping == Mapping.TPT)
            {
                Assert.Equal("CustomerView", customerView.Name);
                Assert.Equal("viewSchema", customerView.Schema);
                Assert.Equal(3, specialCustomerType.GetViewMappings().Count());
                Assert.Null(specialCustomerType.GetViewMappings().First().IsSplitEntityTypePrincipal);
                Assert.True(specialCustomerType.GetViewMappings().First().IncludesDerivedTypes);
                Assert.Null(specialCustomerType.GetViewMappings().Last().IsSplitEntityTypePrincipal);
                Assert.True(specialCustomerType.GetViewMappings().Last().IncludesDerivedTypes);

                var specialCustomerView = specialCustomerType.GetViewMappings().Select(t => t.Table)
                    .First(t => t.Name == "SpecialCustomerView");
                Assert.Null(specialCustomerView.Schema);
                Assert.Equal(7, specialCustomerView.Columns.Count());

                Assert.True(specialCustomerView.EntityTypeMappings.Single(m => m.TypeBase == specialCustomerType).IsSharedTablePrincipal);

                var specialtyColumn = specialCustomerView.Columns.Single(c => c.Name == nameof(SpecialCustomer.Specialty));
                Assert.False(specialtyColumn.IsNullable);

                Assert.Null(customerType.FindDiscriminatorProperty());
                Assert.Equal("Customer", customerType.GetDiscriminatorValue());
                Assert.Null(specialCustomerType.FindDiscriminatorProperty());
                Assert.Equal("SpecialCustomer", specialCustomerType.GetDiscriminatorValue());
            }
            else
            {
                var specialCustomerViewMapping = specialCustomerType.GetViewMappings().Single();
                Assert.Null(specialCustomerViewMapping.IsSplitEntityTypePrincipal);
                var specialCustomerView = specialCustomerViewMapping.View;
                var specialtyColumn = specialCustomerView.Columns.Single(c => c.Name == nameof(SpecialCustomer.Specialty));

                var extraSpecialCustomerViewMapping = extraSpecialCustomerType.GetViewMappings().Single();
                Assert.Null(extraSpecialCustomerViewMapping.IsSplitEntityTypePrincipal);
                var extraSpecialCustomerView = extraSpecialCustomerViewMapping.View;
                if (mapping == Mapping.TPH)
                {
                    var baseView = abstractBaseType.GetViewMappings().Single().Table;
                    Assert.Equal("BaseView", baseView.Name);
                    Assert.Equal(baseView.Name, abstractBaseType.GetViewName());
                    Assert.Equal(baseView.Name, customerView.Name);
                    Assert.Equal(baseView.Schema, customerView.Schema);
                    Assert.True(specialCustomerViewMapping.IncludesDerivedTypes);
                    Assert.Same(customerView, specialCustomerView);

                    Assert.Equal(13, specialCustomerView.Columns.Count());

                    Assert.Equal(6, specialCustomerView.EntityTypeMappings.Count());
                    Assert.True(specialCustomerView.EntityTypeMappings.First().IsSharedTablePrincipal);
                    Assert.Null(specialCustomerView.EntityTypeMappings.First().IsSplitEntityTypePrincipal);
                    Assert.False(specialCustomerView.EntityTypeMappings.Last().IsSharedTablePrincipal);
                    Assert.Null(specialCustomerView.EntityTypeMappings.Last().IsSplitEntityTypePrincipal);

                    Assert.True(specialtyColumn.IsNullable);
                }
                else
                {
                    Assert.False(specialCustomerViewMapping.IncludesDerivedTypes);
                    Assert.NotSame(customerView, specialCustomerView);

                    Assert.Null(customerView.EntityTypeMappings.Single().IsSharedTablePrincipal);
                    Assert.Null(customerView.EntityTypeMappings.Single().IsSplitEntityTypePrincipal);
                    Assert.Equal(6, customerView.Columns.Count());
                    Assert.Same(
                        abstractBaseType.FindComplexProperty(nameof(AbstractBase.Tag))!.ComplexType.FindProperty(nameof(Tag.Name)),
                        Assert.Single(customerView.FindColumn("Tag_Name")!.PropertyMappings).Property);

                    Assert.Single(specialCustomerView.EntityTypeMappings);

                    Assert.Equal(10, specialCustomerView.Columns.Count());

                    Assert.False(specialtyColumn.IsNullable);

                    Assert.Equal(2, extraSpecialCustomerView.EntityTypeMappings.Count());
                    Assert.True(extraSpecialCustomerView.EntityTypeMappings.First().IsSharedTablePrincipal);
                    Assert.Null(extraSpecialCustomerView.EntityTypeMappings.First().IsSplitEntityTypePrincipal);
                    Assert.False(extraSpecialCustomerView.EntityTypeMappings.Last().IsSharedTablePrincipal);
                    Assert.Null(extraSpecialCustomerView.EntityTypeMappings.Last().IsSplitEntityTypePrincipal);

                    Assert.Equal(12, extraSpecialCustomerView.Columns.Count());
                }
            }
        }

        private static void AssertTables(IRelationalModel model, Mapping mapping)
        {
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var orderMapping = orderType.GetTableMappings().Single();
            Assert.Null(orderMapping.IncludesDerivedTypes);
            Assert.Equal(
                [nameof(Order.Id), nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.OrderDate)],
                orderMapping.ColumnMappings.Select(m => m.Property.Name));

            var ordersTable = orderMapping.Table;
            Assert.Same(ordersTable, model.FindTable(ordersTable.Name, ordersTable.Schema));
            Assert.Equal(
                [
                    nameof(Order), nameof(OrderDetails), "OrderDetails.BillingAddress#Address", "OrderDetails.ShippingAddress#Address"
                ],
                ordersTable.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));
            Assert.Equal(
                [
                    nameof(Order.Id),
                    nameof(Order.AlternateId),
                    nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Number),
                    nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Value),
                    nameof(Order.CustomerId),
                    "Details_Active",
                    "Details_BillingAddress_City",
                    "Details_BillingAddress_Street",
                    "Details_ShippingAddress_City",
                    "Details_ShippingAddress_Street",
                    nameof(Order.OrderDate)
                ],
                ordersTable.Columns.Select(m => m.Name));
            Assert.Equal("Order", ordersTable.Name);
            Assert.Null(ordersTable.Schema);
            Assert.False(ordersTable.IsExcludedFromMigrations);
            Assert.True(ordersTable.IsShared);

            var orderDate = orderType.FindProperty(nameof(Order.OrderDate))!;

            var orderDateMapping = orderDate.GetTableColumnMappings().Single();
            Assert.NotNull(orderDateMapping.TypeMapping);
            Assert.Equal("default_datetime_mapping", orderDateMapping.TypeMapping.StoreType);
            Assert.Same(orderMapping, orderDateMapping.TableMapping);

            var orderDateColumn = orderDateMapping.Column;
            Assert.Same(orderDateColumn, ordersTable.FindColumn("OrderDate"));
            Assert.Same(orderDateColumn, orderDate.FindColumn(StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema)));
            Assert.Same(orderDateColumn, ordersTable.FindColumn(orderDate));
            Assert.Equal("OrderDate", orderDateColumn.Name);
            Assert.Equal("default_datetime_mapping", orderDateColumn.StoreType);
            Assert.False(orderDateColumn.IsNullable);
            Assert.Same(ordersTable, orderDateColumn.Table);
            Assert.Same(orderDateMapping, orderDateColumn.FindColumnMapping(orderType));

            var orderPk = orderType.FindPrimaryKey()!;
            var orderPkConstraint = orderPk.GetMappedConstraints().Single();

            Assert.Equal("PK_Order", orderPkConstraint.Name);
            Assert.Equal(nameof(Order.Id), orderPkConstraint.Columns.Single().Name);
            Assert.Same(ordersTable, orderPkConstraint.Table);
            Assert.True(orderPkConstraint.GetIsPrimaryKey());
            Assert.Same(orderPkConstraint, ordersTable.UniqueConstraints.Last());
            Assert.Same(orderPkConstraint, ordersTable.PrimaryKey);

            var orderAk = orderType.GetKeys().Single(k => k != orderPk);
            var orderAkConstraint = orderAk.GetMappedConstraints().Single();

            Assert.Equal("AK_AlternateId", orderAkConstraint.Name);
            Assert.Equal(nameof(Order.AlternateId), orderAkConstraint.Columns.Single().Name);
            Assert.Same(ordersTable, orderAkConstraint.Table);
            Assert.False(orderAkConstraint.GetIsPrimaryKey());
            Assert.Same(orderAkConstraint, ordersTable.UniqueConstraints.First());

            var orderDateIndex = orderType.GetIndexes().Single(i => i.Properties.Any(p => p.Name == nameof(Order.OrderDate)));
            var orderDateTableIndex = orderDateIndex.GetMappedTableIndexes().Single();

            Assert.Equal("IX_OrderDate", orderDateTableIndex.Name);
            Assert.Equal(nameof(Order.OrderDate), orderDateTableIndex.Columns.Single().Name);
            Assert.Same(ordersTable, orderDateTableIndex.Table);
            Assert.True(orderDateTableIndex.IsUnique);
            Assert.Null(orderDateTableIndex.Filter);
            Assert.Equal(orderDateTableIndex, ordersTable.Indexes.Last());

            var orderCustomerIndex = orderType.GetIndexes().Single(i => i.Properties.Any(p => p.Name == nameof(Order.CustomerId)));
            var orderTableIndex = orderCustomerIndex.GetMappedTableIndexes().Single();

            Assert.Equal("IX_Order_CustomerId", orderTableIndex.Name);
            Assert.Equal(nameof(Order.CustomerId), orderTableIndex.Columns.Single().Name);
            Assert.Same(ordersTable, orderTableIndex.Table);
            Assert.False(orderTableIndex.IsUnique);
            Assert.Null(orderTableIndex.Filter);
            Assert.Equal(orderCustomerIndex, orderTableIndex.MappedIndexes.Single());
            Assert.Same(orderTableIndex, ordersTable.Indexes.First());

            var orderDateFk = orderType.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(DateDetails));
            var orderDateFkConstraint = orderDateFk.GetMappedConstraints().Single();

            Assert.Equal("FK_DateDetails", orderDateFkConstraint.Name);
            Assert.Equal(nameof(Order.OrderDate), orderDateFkConstraint.Columns.Single().Name);
            Assert.Equal(nameof(DateDetails.Date), orderDateFkConstraint.PrincipalColumns.Single().Name);
            Assert.Equal("PK_DateDetails", orderDateFkConstraint.PrincipalUniqueConstraint.Name);
            Assert.Equal("DateDetails", orderDateFkConstraint.PrincipalTable.Name);

            var orderCustomerFk = orderType.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Customer));

            var abstractBaseType = model.Model.FindEntityType(typeof(AbstractBase))!;
            var abstractCustomerType = model.Model.FindEntityType(typeof(AbstractCustomer))!;
            var customerType = model.Model.FindEntityType(typeof(Customer))!;
            var specialCustomerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;
            var extraSpecialCustomerType = model.Model.FindEntityType(typeof(ExtraSpecialCustomer))!;
            var orderDetailsOwnership = orderType.FindNavigation(nameof(Order.Details))!.ForeignKey;
            var orderDetailsType = orderDetailsOwnership.DeclaringEntityType;
            Assert.Same(ordersTable, orderDetailsType.GetTableMappings().Single().Table);
            Assert.Equal(
                ordersTable.GetReferencingRowInternalForeignKeys(orderType), ordersTable.GetRowInternalForeignKeys(orderDetailsType));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersTable.Name),
                Assert.Throws<InvalidOperationException>(() => ordersTable.GetReferencingRowInternalForeignKeys(specialCustomerType))
                    .Message);
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersTable.Name),
                Assert.Throws<InvalidOperationException>(() => ordersTable.GetRowInternalForeignKeys(specialCustomerType)).Message);
            Assert.False(ordersTable.IsOptional(orderType));
            Assert.True(ordersTable.IsOptional(orderDetailsType));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersTable.Name),
                Assert.Throws<InvalidOperationException>(() => ordersTable.IsOptional(specialCustomerType)).Message);
            Assert.Empty(orderDetailsOwnership.GetMappedConstraints());
            Assert.Equal(2, orderDetailsType.GetForeignKeys().Count());

            var orderDetailsDateIndex = orderDetailsType.GetIndexes().Single(i => i.Properties.Any(p => p.Name == nameof(Order.OrderDate)));
            var orderDetailsDateTableIndex = orderDetailsDateIndex.GetMappedTableIndexes().Single();
            Assert.Same(orderDateTableIndex, orderDetailsDateTableIndex);
            Assert.Equal([orderDateIndex, orderDetailsDateIndex], orderDateTableIndex.MappedIndexes);

            var orderDetailsPk = orderDetailsType.FindPrimaryKey()!;
            Assert.Same(orderPkConstraint, orderDetailsPk.GetMappedConstraints().Single());

            var orderDetailsPkProperty = orderDetailsPk.Properties.Single();
            Assert.Equal("OrderId", orderDetailsPkProperty.GetColumnName());

            var billingAddressOwnership = orderDetailsType.FindNavigation(nameof(OrderDetails.BillingAddress))!.ForeignKey;
            Assert.True(billingAddressOwnership.IsRequiredDependent);

            var billingAddressType = billingAddressOwnership.DeclaringEntityType;

            var shippingAddressOwnership = orderDetailsType.FindNavigation(nameof(OrderDetails.ShippingAddress))!.ForeignKey;
            Assert.True(shippingAddressOwnership.IsRequiredDependent);

            var shippingAddressType = shippingAddressOwnership.DeclaringEntityType;

            Assert.Equal(
                [orderPk, billingAddressType.FindPrimaryKey(), shippingAddressType.FindPrimaryKey(), orderDetailsPk],
                orderPkConstraint.MappedKeys);

            var orderDetailsDate = orderDetailsType.FindProperty(nameof(OrderDetails.OrderDate));
            Assert.Equal([orderDate, orderDetailsDate], orderDateColumn.PropertyMappings.Select(m => m.Property));

            var orderDetailsAk = orderDetailsType.GetKeys().Single(k => k != orderDetailsPk);
            var orderDetailsAkConstraint = orderDetailsAk.GetMappedConstraints().Single();
            Assert.Same(orderAkConstraint, orderDetailsAkConstraint);
            Assert.Equal([orderAk, orderDetailsAk], orderAkConstraint.MappedKeys);

            var orderDetailsDateFk = orderDetailsType.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(DateDetails));
            var orderDetailsDateFkConstraint = orderDateFk.GetMappedConstraints().Single();
            Assert.Same(orderDateFkConstraint, orderDetailsDateFkConstraint);
            Assert.Equal([orderDateFk, orderDetailsDateFk], orderDateFkConstraint.MappedForeignKeys);

            Assert.Equal("FK_DateDetails", orderDateFkConstraint.Name);

            var ordersCustomerIndex = orderType.FindIndex(orderCustomerFk.Properties)!;
            Assert.Equal("IX_Order_CustomerId", ordersCustomerIndex.GetDatabaseName());
            Assert.Equal(
                "IX_Order_CustomerId", ordersCustomerIndex.GetDatabaseName(
                    StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema)));
            Assert.Equal("IX_Order_CustomerId", ordersCustomerIndex.GetDefaultDatabaseName());
            Assert.Equal(
                "IX_Order_CustomerId", ordersCustomerIndex.GetDefaultDatabaseName(
                    StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema)));

            Assert.Equal("PK_Order", orderPk.GetName());
            Assert.Equal(
                "PK_Order", orderPk.GetName(
                    StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema)));
            Assert.Equal("PK_Order", orderPk.GetDefaultName());
            Assert.Equal(
                "PK_Order", orderPk.GetDefaultName(
                    StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema)));

            var specialCustomerTable =
                specialCustomerType.GetTableMappings().Select(t => t.Table).Last();
            var specialtyCk = specialCustomerType.GetCheckConstraints().Single();
            Assert.Equal("Specialty", specialtyCk.Name);
            Assert.Equal(
                "Specialty", specialtyCk.GetName(
                    StoreObjectIdentifier.Table(specialCustomerTable.Name, specialCustomerTable.Schema)));
            Assert.Equal("Specialty", specialtyCk.GetDefaultName());
            Assert.Equal(
                "Specialty", specialtyCk.GetDefaultName(
                    StoreObjectIdentifier.Table(specialCustomerTable.Name, specialCustomerTable.Schema)));

            var customerTable = customerType.GetTableMappings().Last().Table;
            Assert.False(customerTable.IsOptional(customerType));
            if (mapping == Mapping.TPC)
            {
                Assert.Equal(
                    RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), customerTable.Name),
                    Assert.Throws<InvalidOperationException>(() => customerTable.IsOptional(specialCustomerType)).Message);
            }
            else
            {
                Assert.False(customerTable.IsOptional(specialCustomerType));
                Assert.False(customerTable.IsOptional(extraSpecialCustomerType));
            }

            var orderTrigger = Assert.Single(orderType.GetDeclaredTriggers());
            Assert.Equal("Order_Trigger", orderTrigger.GetDatabaseName());
            Assert.Equal("Order", orderTrigger.GetTableName());
            Assert.Null(orderTrigger.GetTableSchema());

            var customerPk = specialCustomerType.FindPrimaryKey()!;

            var complexType = abstractBaseType.GetComplexProperties().Single().ComplexType;

            foreach (var columnMapping in complexType.GetTableMappings().SelectMany(m => m.ColumnMappings))
            {
                Assert.Equal("Tag_Name", columnMapping.Column.Name);
                Assert.Same(complexType.FindProperty(nameof(Tag.Name)), columnMapping.Property);
            }

            if (mapping == Mapping.TPT)
            {
                var baseTable = abstractBaseType.GetTableMappings().Single().Table;
                Assert.Equal("AbstractBase", baseTable.Name);
                Assert.Equal(nameof(Customer), customerTable.Name);
                Assert.Null(abstractCustomerType.GetTableName());
                Assert.Equal(nameof(SpecialCustomer), specialCustomerType.GetTableName());

                Assert.Same(baseTable, complexType.GetTableMappings().Single().Table);

                Assert.Equal(3, specialCustomerType.GetTableMappings().Count());
                Assert.Null(specialCustomerType.GetTableMappings().First().IsSplitEntityTypePrincipal);
                Assert.True(specialCustomerType.GetTableMappings().First().IncludesDerivedTypes);
                Assert.Null(specialCustomerType.GetTableMappings().Last().IsSplitEntityTypePrincipal);
                Assert.True(specialCustomerType.GetTableMappings().Last().IncludesDerivedTypes);

                Assert.Equal("SpecialCustomer", specialCustomerTable.Name);
                Assert.Equal(7, specialCustomerTable.Columns.Count());

                Assert.True(
                    specialCustomerTable.EntityTypeMappings.Single(m => m.TypeBase == specialCustomerType).IsSharedTablePrincipal);

                var specialtyColumn = specialCustomerTable.Columns.Single(c => c.Name == nameof(SpecialCustomer.Specialty));
                Assert.False(specialtyColumn.IsNullable);

                var addressColumn = specialCustomerTable.Columns.Single(c =>
                    c.Name == nameof(SpecialCustomer.Details) + "_" + nameof(CustomerDetails.Address));
                Assert.False(addressColumn.IsNullable);
                var specialtyProperty = specialtyColumn.PropertyMappings.First().Property;

                Assert.Equal(
                    RelationalStrings.PropertyNotMappedToTable(
                        nameof(SpecialCustomer.Specialty), nameof(SpecialCustomer), "Customer"),
                    Assert.Throws<InvalidOperationException>(() =>
                            specialtyProperty.IsColumnNullable(StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)))
                        .Message);

                var abstractStringColumn = specialCustomerTable.Columns.Single(c => c.Name == nameof(AbstractCustomer.AbstractString));
                Assert.False(specialtyColumn.IsNullable);
                Assert.Equal(2, specialtyColumn.PropertyMappings.Count);

                var abstractStringProperty = abstractStringColumn.PropertyMappings.First().Property;
                Assert.Equal(2, abstractStringProperty.GetTableColumnMappings().Count());
                Assert.Equal(
                    [StoreObjectIdentifier.Table(specialCustomerTable.Name, specialCustomerTable.Schema)],
                    abstractStringProperty.GetMappedStoreObjects(StoreObjectType.Table));

                var extraSpecialCustomerTable =
                    extraSpecialCustomerType.GetTableMappings().Select(t => t.Table).First(t => t.Name == "ExtraSpecialCustomer");

                Assert.Empty(customerTable.CheckConstraints);
                Assert.Same(specialtyCk, specialCustomerTable.CheckConstraints.Single());
                Assert.Empty(extraSpecialCustomerTable.CheckConstraints);

                Assert.Equal(4, customerPk.GetMappedConstraints().Count());
                var specialCustomerPkConstraint = specialCustomerTable.PrimaryKey!;
                Assert.Equal("PK_SpecialCustomer", specialCustomerPkConstraint.Name);
                Assert.Same(specialCustomerPkConstraint.MappedKeys.First(), customerPk);

                var idProperty = customerPk.Properties.Single();
                Assert.Equal(10, idProperty.GetTableColumnMappings().Count());
                Assert.Equal(
                    [
                        StoreObjectIdentifier.Table(baseTable.Name, baseTable.Schema),
                        StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema),
                        StoreObjectIdentifier.Table(specialCustomerTable.Name, specialCustomerTable.Schema),
                        StoreObjectIdentifier.Table(extraSpecialCustomerTable.Name, extraSpecialCustomerTable.Schema)
                    ],
                    idProperty.GetMappedStoreObjects(StoreObjectType.Table));

                var customerFk = customerTable.ForeignKeyConstraints.Single();
                Assert.Equal("FK_Customer_AbstractBase_Id", customerFk.Name);
                Assert.NotNull(customerFk.MappedForeignKeys.Single());
                Assert.Same(baseTable, customerFk.PrincipalTable);

                var orderCustomerFkConstraint = orderCustomerFk.GetMappedConstraints().Single();

                Assert.Equal("FK_Order_Customer_CustomerId", orderCustomerFkConstraint.Name);
                Assert.Equal(nameof(Order.CustomerId), orderCustomerFkConstraint.Columns.Single().Name);
                Assert.Equal(nameof(Customer.Id), orderCustomerFkConstraint.PrincipalColumns.Single().Name);
                Assert.Same(ordersTable, orderCustomerFkConstraint.Table);
                Assert.Equal("Customer", orderCustomerFkConstraint.PrincipalTable.Name);
                Assert.Equal(ReferentialAction.Cascade, orderCustomerFkConstraint.OnDeleteAction);
                Assert.Equal(orderCustomerFk, orderCustomerFkConstraint.MappedForeignKeys.Single());
                Assert.Equal([orderDateFkConstraint, orderCustomerFkConstraint], ordersTable.ForeignKeyConstraints);
                Assert.Empty(ordersTable.ReferencingForeignKeyConstraints);

                Assert.Equal(orderCustomerFkConstraint.Name, orderCustomerFk.GetConstraintName());
                Assert.Equal(
                    orderCustomerFkConstraint.Name, orderCustomerFk.GetConstraintName(
                        StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema),
                        StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)));
                Assert.Equal(orderCustomerFkConstraint.Name, orderCustomerFk.GetDefaultName());
                Assert.Equal(
                    orderCustomerFkConstraint.Name, orderCustomerFk.GetDefaultName(
                        StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema),
                        StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)));

                var specialCustomerUniqueConstraint = baseTable.UniqueConstraints.Single(c => !c.GetIsPrimaryKey());
                Assert.Equal("AK_AbstractBase_SpecialtyAk", specialCustomerUniqueConstraint.Name);
                Assert.NotNull(specialCustomerUniqueConstraint.MappedKeys.Single());

                var foreignKeys = specialCustomerTable.ForeignKeyConstraints.ToArray();

                Assert.Equal(3, foreignKeys.Length);

                var specialCustomerFkConstraint = foreignKeys[0];
                Assert.Equal("FK_SpecialCustomer_AbstractBase_RelatedCustomerSpecialty", specialCustomerFkConstraint.Name);
                Assert.NotNull(specialCustomerFkConstraint.MappedForeignKeys.Single());
                Assert.Same(baseTable, specialCustomerFkConstraint.PrincipalTable);

                var specialCustomerTptFkConstraint = foreignKeys[1];
                Assert.Equal("FK_SpecialCustomer_Customer_Id", specialCustomerTptFkConstraint.Name);
                Assert.NotNull(specialCustomerTptFkConstraint.MappedForeignKeys.Single());
                Assert.Same(customerTable, specialCustomerTptFkConstraint.PrincipalTable);
                Assert.Equal(ReferentialAction.Cascade, specialCustomerTptFkConstraint.OnDeleteAction);

                var anotherSpecialCustomerFkConstraint = foreignKeys[2];
                Assert.Equal("FK_SpecialCustomer_SpecialCustomer_AnotherRelatedCustomerId", anotherSpecialCustomerFkConstraint.Name);
                Assert.NotNull(anotherSpecialCustomerFkConstraint.MappedForeignKeys.Single());
                Assert.Same(specialCustomerTable, anotherSpecialCustomerFkConstraint.PrincipalTable);
                Assert.Equal(ReferentialAction.Cascade, specialCustomerTptFkConstraint.OnDeleteAction);

                Assert.Equal(
                    [orderCustomerFkConstraint, specialCustomerTptFkConstraint], customerTable.ReferencingForeignKeyConstraints);

                var specialCustomerDbIndex = specialCustomerTable.Indexes.Last();
                Assert.Equal("IX_SpecialCustomer_RelatedCustomerSpecialty", specialCustomerDbIndex.Name);
                Assert.NotNull(specialCustomerDbIndex.MappedIndexes.Single());

                var anotherSpecialCustomerDbIndex = specialCustomerTable.Indexes.First();
                Assert.Equal("IX_SpecialCustomer_AnotherRelatedCustomerId", anotherSpecialCustomerDbIndex.Name);
                Assert.NotNull(anotherSpecialCustomerDbIndex.MappedIndexes.Single());

                Assert.Null(customerType.FindDiscriminatorProperty());
                Assert.Equal("Customer", customerType.GetDiscriminatorValue());
                Assert.Null(specialCustomerType.FindDiscriminatorProperty());
                Assert.Equal("SpecialCustomer", specialCustomerType.GetDiscriminatorValue());
            }
            else
            {
                var specialCustomerTypeMapping = specialCustomerType.GetTableMappings().Single();
                Assert.Null(specialCustomerTypeMapping.IsSplitEntityTypePrincipal);

                var specialtyColumn = specialCustomerTable.Columns.Single(c => c.Name == nameof(SpecialCustomer.Specialty));

                var specialCustomerPkConstraint = specialCustomerTable.PrimaryKey!;
                var specialCustomerUniqueConstraint = specialCustomerTable.UniqueConstraints.Single(c => !c.GetIsPrimaryKey());
                var specialCustomerDbIndex = specialCustomerTable.Indexes.Last();
                var anotherSpecialCustomerDbIndex = specialCustomerTable.Indexes.First();

                var idProperty = customerPk.Properties.Single();

                if (mapping == Mapping.TPH)
                {
                    var baseTable = abstractBaseType.GetTableMappings().Single().Table;
                    Assert.Equal("AbstractBase", baseTable.Name);
                    Assert.Equal(baseTable.Name, abstractBaseType.GetTableName());
                    Assert.Equal(baseTable.Name, customerTable.Name);
                    Assert.Equal(baseTable.Name, abstractCustomerType.GetTableName());
                    Assert.Equal(baseTable.Name, specialCustomerType.GetTableName());

                    Assert.Same(baseTable, complexType.GetTableMappings().Single().Table);

                    Assert.True(specialCustomerTypeMapping.IncludesDerivedTypes);
                    Assert.Same(customerTable, specialCustomerTable);

                    Assert.Equal(6, specialCustomerTable.EntityTypeMappings.Count());
                    Assert.True(specialCustomerTable.EntityTypeMappings.First().IsSharedTablePrincipal);
                    Assert.False(specialCustomerTable.EntityTypeMappings.Last().IsSharedTablePrincipal);

                    Assert.Equal(13, specialCustomerTable.Columns.Count());

                    var addressColumn = specialCustomerTable.Columns.Single(c =>
                        c.Name == nameof(SpecialCustomer.Details) + "_" + nameof(CustomerDetails.Address));

                    Assert.True(specialtyColumn.IsNullable);
                    Assert.True(addressColumn.IsNullable);

                    var abstractStringColumn = specialCustomerTable.Columns.Single(c => c.Name == nameof(AbstractCustomer.AbstractString));
                    Assert.True(abstractStringColumn.IsNullable);
                    Assert.Equal(3, abstractStringColumn.PropertyMappings.Count);

                    var abstractStringProperty = abstractStringColumn.PropertyMappings.First().Property;
                    Assert.Equal(3, abstractStringProperty.GetTableColumnMappings().Count());
                    Assert.Equal(
                        [StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)],
                        abstractStringProperty.GetMappedStoreObjects(StoreObjectType.Table));

                    Assert.Equal(5, idProperty.GetTableColumnMappings().Count());
                    Assert.Equal(
                        [StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)],
                        idProperty.GetMappedStoreObjects(StoreObjectType.Table));

                    var orderCustomerFkConstraint = orderCustomerFk.GetMappedConstraints().Single();

                    Assert.Equal("FK_Order_" + baseTable.Name + "_CustomerId", orderCustomerFkConstraint.Name);
                    Assert.Equal(nameof(Order.CustomerId), orderCustomerFkConstraint.Columns.Single().Name);
                    Assert.Equal(nameof(Customer.Id), orderCustomerFkConstraint.PrincipalColumns.Single().Name);
                    Assert.Same(ordersTable, orderCustomerFkConstraint.Table);
                    Assert.Equal(baseTable.Name, orderCustomerFkConstraint.PrincipalTable.Name);
                    Assert.Equal(ReferentialAction.Cascade, orderCustomerFkConstraint.OnDeleteAction);
                    Assert.Equal(orderCustomerFk, orderCustomerFkConstraint.MappedForeignKeys.Single());
                    Assert.Equal([orderDateFkConstraint, orderCustomerFkConstraint], ordersTable.ForeignKeyConstraints);
                    Assert.Empty(ordersTable.ReferencingForeignKeyConstraints);

                    Assert.Equal(orderCustomerFkConstraint.Name, orderCustomerFk.GetConstraintName());
                    Assert.Equal(
                        orderCustomerFkConstraint.Name, orderCustomerFk.GetConstraintName(
                            StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema),
                            StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)));
                    Assert.Equal(orderCustomerFkConstraint.Name, orderCustomerFk.GetDefaultName());
                    Assert.Equal(
                        orderCustomerFkConstraint.Name, orderCustomerFk.GetDefaultName(
                            StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema),
                            StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)));

                    Assert.Equal("PK_" + baseTable.Name, specialCustomerPkConstraint.Name);
                    Assert.Equal("AK_AbstractBase_SpecialtyAk", specialCustomerUniqueConstraint.Name);

                    var specialCustomerFkConstraint = specialCustomerTable.ForeignKeyConstraints.Last();
                    Assert.Equal("FK_AbstractBase_AbstractBase_RelatedCustomerSpecialty", specialCustomerFkConstraint.Name);
                    Assert.NotNull(specialCustomerFkConstraint.MappedForeignKeys.Single());

                    var anotherSpecialCustomerFkConstraint = specialCustomerTable.ForeignKeyConstraints.First();
                    Assert.Equal("FK_AbstractBase_AbstractBase_AnotherRelatedCustomerId", anotherSpecialCustomerFkConstraint.Name);
                    Assert.NotNull(anotherSpecialCustomerFkConstraint.MappedForeignKeys.Single());

                    Assert.Equal(
                        [anotherSpecialCustomerFkConstraint, specialCustomerFkConstraint, orderCustomerFkConstraint],
                        customerTable.ReferencingForeignKeyConstraints);

                    Assert.Equal("IX_AbstractBase_RelatedCustomerSpecialty", specialCustomerDbIndex.Name);
                    Assert.Equal("IX_AbstractBase_AnotherRelatedCustomerId", anotherSpecialCustomerDbIndex.Name);
                }
                else
                {
                    Assert.Null(abstractBaseType.GetTableName());
                    Assert.Equal(nameof(Customer), customerTable.Name);
                    Assert.Null(abstractCustomerType.GetTableName());
                    Assert.Equal(nameof(SpecialCustomer), specialCustomerType.GetTableName());

                    Assert.Equal(
                        idProperty.GetTableColumnMappings().Select(m => m.TableMapping.Table).OrderBy(t => t.Name),
                        complexType.GetTableMappings().Select(m => m.Table).OrderBy(t => t.Name));

                    Assert.False(specialCustomerTypeMapping.IncludesDerivedTypes);
                    Assert.NotSame(customerTable, specialCustomerTable);

                    Assert.Empty(ordersTable.ReferencingForeignKeyConstraints);
                    Assert.Empty(customerTable.ReferencingForeignKeyConstraints);

                    Assert.Null(customerTable.EntityTypeMappings.Single().IsSharedTablePrincipal);
                    Assert.Equal(6, customerTable.Columns.Count());

                    Assert.Single(specialCustomerTable.EntityTypeMappings);

                    var abstractStringColumn = specialCustomerTable.Columns.Single(c => c.Name == nameof(AbstractCustomer.AbstractString));
                    Assert.False(specialtyColumn.IsNullable);

                    var extraSpecialCustomerTable =
                        extraSpecialCustomerType.GetTableMappings().Select(t => t.Table).First(t => t.Name == "ExtraSpecialCustomer");

                    Assert.Equal(2, extraSpecialCustomerTable.EntityTypeMappings.Count());

                    var addressColumn = extraSpecialCustomerTable.Columns.Single(c =>
                        c.Name == nameof(SpecialCustomer.Details) + "_" + nameof(CustomerDetails.Address));
                    Assert.False(addressColumn.IsNullable);

                    var abstractStringProperty = abstractStringColumn.PropertyMappings.Single().Property;
                    Assert.Equal(2, abstractStringProperty.GetTableColumnMappings().Count());
                    Assert.Equal(
                        [
                            StoreObjectIdentifier.Table(specialCustomerTable.Name, specialCustomerTable.Schema),
                            StoreObjectIdentifier.Table(extraSpecialCustomerTable.Name, extraSpecialCustomerTable.Schema)
                        ],
                        abstractStringProperty.GetMappedStoreObjects(StoreObjectType.Table));

                    Assert.Equal(3, idProperty.GetTableColumnMappings().Count());
                    Assert.Equal(
                        [
                            StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema),
                            StoreObjectIdentifier.Table(specialCustomerTable.Name, specialCustomerTable.Schema),
                            StoreObjectIdentifier.Table(extraSpecialCustomerTable.Name, extraSpecialCustomerTable.Schema)
                        ],
                        idProperty.GetMappedStoreObjects(StoreObjectType.Table));

                    // Derived principal entity types are mapped to different tables, so the constraint is not enforceable
                    Assert.Empty(orderCustomerFk.GetMappedConstraints());

                    Assert.Null(orderCustomerFk.GetConstraintName());
                    Assert.Null(
                        orderCustomerFk.GetConstraintName(
                            StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema),
                            StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)));
                    Assert.Null(orderCustomerFk.GetDefaultName());
                    Assert.Null(
                        orderCustomerFk.GetDefaultName(
                            StoreObjectIdentifier.Table(ordersTable.Name, ordersTable.Schema),
                            StoreObjectIdentifier.Table(customerTable.Name, customerTable.Schema)));

                    Assert.Equal("PK_SpecialCustomer", specialCustomerPkConstraint.Name);
                    Assert.Equal("AK_SpecialCustomer_SpecialtyAk", specialCustomerUniqueConstraint.Name);

                    Assert.Empty(specialCustomerTable.ForeignKeyConstraints);

                    Assert.Equal("IX_SpecialCustomer_RelatedCustomerSpecialty", specialCustomerDbIndex.Name);
                    Assert.Equal("IX_SpecialCustomer_AnotherRelatedCustomerId", anotherSpecialCustomerDbIndex.Name);
                }

                Assert.Same(specialCustomerPkConstraint.MappedKeys.First(), customerPk);

                Assert.NotNull(specialCustomerUniqueConstraint.MappedKeys.Single());

                Assert.NotNull(specialCustomerDbIndex.MappedIndexes.Single());
                Assert.NotNull(specialCustomerDbIndex.MappedIndexes.Single());
            }
        }

        private static void AssertSprocs(IRelationalModel model, Mapping mapping, bool mappedToTables = false)
        {
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var orderInsertMapping = orderType.GetInsertStoredProcedureMappings().Single();
            Assert.Null(orderInsertMapping.IncludesDerivedTypes);
            Assert.Same(orderType.GetInsertStoredProcedure(), orderInsertMapping.StoredProcedure);

            Assert.Equal(
                [nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.OrderDate)],
                orderInsertMapping.ParameterMappings.Select(m => m.Property.Name));

            Assert.Equal(
                [nameof(Order.Id)],
                orderInsertMapping.ResultColumnMappings.Select(m => m.Property.Name));
            Assert.Equal(orderInsertMapping.ResultColumnMappings, orderInsertMapping.ColumnMappings);

            var ordersInsertSproc = orderInsertMapping.StoreStoredProcedure;
            Assert.Same(ordersInsertSproc, orderInsertMapping.Table);
            Assert.Equal("Order_Insert", ordersInsertSproc.Name);
            Assert.Null(ordersInsertSproc.Schema);
            Assert.False(ordersInsertSproc.IsShared);
            Assert.Same(ordersInsertSproc, model.FindStoredProcedure(ordersInsertSproc.Name, ordersInsertSproc.Schema));
            Assert.Equal(
                [nameof(Order)],
                ordersInsertSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

            Assert.Equal(
                [nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.OrderDate)],
                ordersInsertSproc.Parameters.Select(m => m.Name));

            Assert.Equal(
                [0, 1, 2],
                ordersInsertSproc.Parameters.Select(m => m.Position));

            Assert.Equal(
                [nameof(Order.Id)],
                ordersInsertSproc.ResultColumns.Select(m => m.Name));
            Assert.Equal(ordersInsertSproc.ResultColumns, ordersInsertSproc.Columns);

            var orderDate = orderType.FindProperty(nameof(Order.OrderDate))!;

            var orderDateInsertMapping = orderDate.GetInsertStoredProcedureParameterMappings().Single();
            Assert.NotNull(orderDateInsertMapping.TypeMapping);
            Assert.Equal("default_datetime_mapping", orderDateInsertMapping.TypeMapping.StoreType);
            Assert.Same(orderInsertMapping, orderDateInsertMapping.TableMapping);

            var orderDateParameter = orderDateInsertMapping.StoreParameter;
            Assert.Same(orderDateInsertMapping.StoreParameter, orderDateInsertMapping.Column);
            Assert.Same(orderDateParameter, ordersInsertSproc.FindParameter("OrderDate"));
            Assert.Same(orderDateParameter, ordersInsertSproc.FindParameter(orderDate));
            Assert.Equal("OrderDate", orderDateParameter.Name);
            Assert.Equal("default_datetime_mapping", orderDateParameter.StoreType);
            Assert.False(orderDateParameter.IsNullable);
            Assert.Equal(ParameterDirection.Input, orderDateParameter.Direction);
            Assert.Same(ordersInsertSproc, orderDateParameter.StoredProcedure);
            Assert.Same(orderDateParameter.StoredProcedure, orderDateParameter.Table);
            Assert.Same(orderDateInsertMapping, orderDateParameter.FindParameterMapping(orderType));

            var abstractBaseType = model.Model.FindEntityType(typeof(AbstractBase))!;
            var abstractCustomerType = model.Model.FindEntityType(typeof(AbstractCustomer))!;
            var customerType = model.Model.FindEntityType(typeof(Customer))!;
            var specialCustomerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;
            var extraSpecialCustomerType = model.Model.FindEntityType(typeof(ExtraSpecialCustomer))!;
            var orderDetailsOwnership = orderType.FindNavigation(nameof(Order.Details))!.ForeignKey;
            var orderDetailsType = orderDetailsOwnership.DeclaringEntityType;

            Assert.Empty(ordersInsertSproc.GetReferencingRowInternalForeignKeys(orderType));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersInsertSproc.Name),
                Assert.Throws<InvalidOperationException>(() => ordersInsertSproc.GetReferencingRowInternalForeignKeys(specialCustomerType))
                    .Message);
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersInsertSproc.Name),
                Assert.Throws<InvalidOperationException>(() => ordersInsertSproc.GetRowInternalForeignKeys(specialCustomerType)).Message);
            Assert.False(ordersInsertSproc.IsOptional(orderType));
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(OrderDetails), ordersInsertSproc.Name),
                Assert.Throws<InvalidOperationException>(() => ordersInsertSproc.IsOptional(orderDetailsType)).Message);
            Assert.Equal(
                RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), ordersInsertSproc.Name),
                Assert.Throws<InvalidOperationException>(() => ordersInsertSproc.IsOptional(specialCustomerType)).Message);

            var tableMapping = orderInsertMapping.TableMapping;
            if (mappedToTables)
            {
                Assert.Equal("Order", tableMapping!.Table.Name);
                Assert.Same(orderInsertMapping, tableMapping.InsertStoredProcedureMapping);
            }
            else
            {
                Assert.Null(tableMapping);
            }

            var billingAddressOwnership = orderDetailsType.FindNavigation(nameof(OrderDetails.BillingAddress))!.ForeignKey;
            Assert.True(billingAddressOwnership.IsRequiredDependent);

            var billingAddressType = billingAddressOwnership.DeclaringEntityType;

            var shippingAddressOwnership = orderDetailsType.FindNavigation(nameof(OrderDetails.ShippingAddress))!.ForeignKey;
            Assert.True(shippingAddressOwnership.IsRequiredDependent);

            var billingAddressInsertMapping = billingAddressType.GetInsertStoredProcedureMappings().Single();
            Assert.Same(billingAddressType.GetInsertStoredProcedure(), billingAddressInsertMapping.StoredProcedure);
            Assert.Same(billingAddressType, billingAddressInsertMapping.StoredProcedure.EntityType);

            var billingAddressInsertSproc = billingAddressInsertMapping.StoreStoredProcedure;
            Assert.Equal("BillingAddress_Insert", billingAddressInsertSproc.Name);
            Assert.Null(billingAddressInsertSproc.Schema);
            Assert.Equal(
                ["OrderDetails.BillingAddress#Address"],
                billingAddressInsertSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

            Assert.Equal(
                [nameof(Address.City), nameof(Address.Street), "OrderDetailsOrderId"],
                billingAddressInsertSproc.Parameters.Select(m => m.Name));

            Assert.Empty(billingAddressInsertSproc.ResultColumns.Select(m => m.Name));

            var billingAddressUpdateMapping = billingAddressType.GetUpdateStoredProcedureMappings().Single();
            Assert.Same(billingAddressType.GetUpdateStoredProcedure(), billingAddressUpdateMapping.StoredProcedure);
            Assert.Same(billingAddressType, billingAddressUpdateMapping.StoredProcedure.EntityType);

            var billingAddressUpdateSproc = billingAddressUpdateMapping.StoreStoredProcedure;
            Assert.Equal("BillingAddress_Update", billingAddressUpdateSproc.Name);
            Assert.Null(billingAddressUpdateSproc.Schema);
            Assert.Equal(
                ["OrderDetails.BillingAddress#Address"],
                billingAddressUpdateSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

            Assert.Equal(
                [nameof(Address.City), nameof(Address.Street), "OrderDetailsOrderId_Original"],
                billingAddressUpdateSproc.Parameters.Select(m => m.Name));

            Assert.Empty(billingAddressUpdateSproc.ResultColumns.Select(m => m.Name));

            var billingAddressDeleteMapping = billingAddressType.GetDeleteStoredProcedureMappings().Single();
            Assert.Same(billingAddressType.GetDeleteStoredProcedure(), billingAddressDeleteMapping.StoredProcedure);
            Assert.Same(billingAddressType, billingAddressDeleteMapping.StoredProcedure.EntityType);

            var billingAddressDeleteSproc = billingAddressDeleteMapping.StoreStoredProcedure;
            Assert.Equal("BillingAddress_Delete", billingAddressDeleteSproc.Name);
            Assert.Null(billingAddressDeleteSproc.Schema);
            Assert.Equal(
                ["OrderDetails.BillingAddress#Address"],
                billingAddressDeleteSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

            Assert.Equal(
                ["OrderDetailsOrderId_Original"],
                billingAddressDeleteSproc.Parameters.Select(m => m.Name));

            Assert.Empty(billingAddressDeleteSproc.ResultColumns.Select(m => m.Name));

            Assert.Equal([orderDate], orderDateParameter.PropertyMappings.Select(m => m.Property));

            var specialCustomerInsertSproc =
                specialCustomerType.GetInsertStoredProcedureMappings().Last().StoreStoredProcedure;
            var specialCustomerUpdateSproc =
                specialCustomerType.GetUpdateStoredProcedureMappings().Last().StoreStoredProcedure;
            var specialCustomerDeleteSproc =
                specialCustomerType.GetDeleteStoredProcedureMappings().Last().StoreStoredProcedure;

            var customerInsertSproc = customerType.GetInsertStoredProcedureMappings().Last().StoreStoredProcedure;
            Assert.False(customerInsertSproc.IsOptional(customerType));
            if (mapping == Mapping.TPC)
            {
                Assert.Equal(
                    RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), customerInsertSproc.Name),
                    Assert.Throws<InvalidOperationException>(() => customerInsertSproc.IsOptional(specialCustomerType)).Message);
            }
            else
            {
                Assert.False(customerInsertSproc.IsOptional(specialCustomerType));
                Assert.False(customerInsertSproc.IsOptional(extraSpecialCustomerType));
            }

            var customerUpdateSproc = customerType.GetUpdateStoredProcedureMappings().Last().StoreStoredProcedure;
            Assert.False(customerUpdateSproc.IsOptional(customerType));
            if (mapping == Mapping.TPC)
            {
                Assert.Equal(
                    RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), customerUpdateSproc.Name),
                    Assert.Throws<InvalidOperationException>(() => customerUpdateSproc.IsOptional(specialCustomerType)).Message);
            }
            else
            {
                Assert.False(customerUpdateSproc.IsOptional(specialCustomerType));
                Assert.False(customerUpdateSproc.IsOptional(extraSpecialCustomerType));
            }

            var customerDeleteSproc = customerType.GetDeleteStoredProcedureMappings().Last().StoreStoredProcedure;
            Assert.False(customerDeleteSproc.IsOptional(customerType));
            if (mapping == Mapping.TPC)
            {
                Assert.Equal(
                    RelationalStrings.TableNotMappedEntityType(nameof(SpecialCustomer), customerDeleteSproc.Name),
                    Assert.Throws<InvalidOperationException>(() => customerDeleteSproc.IsOptional(specialCustomerType)).Message);
            }
            else
            {
                Assert.False(customerDeleteSproc.IsOptional(specialCustomerType));
                Assert.False(customerDeleteSproc.IsOptional(extraSpecialCustomerType));
            }

            var customerPk = specialCustomerType.FindPrimaryKey()!;
            var idProperty = customerPk.Properties.Single();

            if (mapping == Mapping.TPT)
            {
                var baseInsertMapping = abstractBaseType.GetInsertStoredProcedureMappings().Single();
                Assert.True(baseInsertMapping.IncludesDerivedTypes);
                Assert.Same(abstractBaseType.GetInsertStoredProcedure(), baseInsertMapping.StoredProcedure);

                Assert.Equal(
                    [nameof(AbstractBase.Id), "SpecialtyAk"],
                    baseInsertMapping.ParameterMappings.Select(m => m.Property.Name));

                Assert.Empty(baseInsertMapping.ResultColumnMappings.Select(m => m.Property.Name));
                Assert.Equal(baseInsertMapping.ResultColumnMappings, baseInsertMapping.ColumnMappings);

                var baseInsertSproc = baseInsertMapping.StoreStoredProcedure;
                Assert.Equal("AbstractBase_Insert", baseInsertSproc.Name);
                Assert.Equal("Customer_Insert", customerInsertSproc.Name);
                Assert.DoesNotContain(abstractCustomerType.GetInsertStoredProcedureMappings(), m => m.IncludesDerivedTypes != false);
                Assert.Equal(
                    "SpecialCustomer_Insert",
                    specialCustomerType.GetInsertStoredProcedureMappings().Single(m => m.IncludesDerivedTypes == true).StoreStoredProcedure
                        .Name);
                Assert.Null(baseInsertSproc.Schema);
                Assert.Equal(
                    [
                        nameof(AbstractBase),
                        nameof(AbstractCustomer),
                        nameof(Customer),
                        nameof(SpecialCustomer),
                        nameof(ExtraSpecialCustomer)
                    ],
                    baseInsertSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

                Assert.Equal(
                    ["InsertId", "SpecialtyAk"],
                    baseInsertSproc.Parameters.Select(m => m.Name));

                Assert.Empty(baseInsertSproc.ResultColumns.Select(m => m.Name));
                Assert.Equal(baseInsertSproc.ResultColumns, baseInsertSproc.Columns);

                var baseUpdateMapping = abstractBaseType.GetUpdateStoredProcedureMappings().Single();
                Assert.True(baseUpdateMapping.IncludesDerivedTypes);
                Assert.Same(abstractBaseType.GetUpdateStoredProcedure(), baseUpdateMapping.StoredProcedure);

                Assert.Equal(
                    [nameof(AbstractBase.Id), "SpecialtyAk"],
                    baseUpdateMapping.ParameterMappings.Select(m => m.Property.Name));

                Assert.Empty(
                    baseUpdateMapping.ResultColumnMappings.Select(m => m.Property.Name));
                Assert.Equal(baseUpdateMapping.ResultColumnMappings, baseUpdateMapping.ColumnMappings);

                var baseUpdateSproc = baseUpdateMapping.StoreStoredProcedure;
                Assert.Equal("AbstractBase_Update", baseUpdateSproc.Name);
                Assert.Equal("Customer_Update", customerUpdateSproc.Name);
                Assert.DoesNotContain(abstractCustomerType.GetUpdateStoredProcedureMappings(), m => m.IncludesDerivedTypes != false);
                Assert.Equal(
                    "SpecialCustomer_Update",
                    specialCustomerType.GetUpdateStoredProcedureMappings().Single(m => m.IncludesDerivedTypes == true).StoreStoredProcedure
                        .Name);

                Assert.Null(baseUpdateSproc.Schema);
                Assert.Equal(
                    [
                        nameof(AbstractBase),
                        nameof(AbstractCustomer),
                        nameof(Customer),
                        nameof(SpecialCustomer),
                        nameof(ExtraSpecialCustomer)
                    ],
                    baseUpdateSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

                Assert.Equal(
                    ["UpdateId", "SpecialtyAk_Original"],
                    baseUpdateSproc.Parameters.Select(m => m.Name));

                Assert.Empty(baseUpdateSproc.ResultColumns.Select(m => m.Name));
                Assert.Equal(baseUpdateSproc.ResultColumns, baseUpdateSproc.Columns);

                var baseDeleteMapping = abstractBaseType.GetDeleteStoredProcedureMappings().Single();
                Assert.True(baseDeleteMapping.IncludesDerivedTypes);
                Assert.Same(abstractBaseType.GetDeleteStoredProcedure(), baseDeleteMapping.StoredProcedure);

                Assert.Equal(
                    [nameof(AbstractBase.Id)],
                    baseDeleteMapping.ParameterMappings.Select(m => m.Property.Name));

                Assert.Empty(
                    baseDeleteMapping.ResultColumnMappings.Select(m => m.Property.Name));
                Assert.Equal(baseDeleteMapping.ResultColumnMappings, baseDeleteMapping.ColumnMappings);

                var baseDeleteSproc = baseDeleteMapping.StoreStoredProcedure;
                Assert.Equal("AbstractBase_Delete", baseDeleteSproc.Name);
                Assert.Equal("Customer_Delete", customerDeleteSproc.Name);
                Assert.DoesNotContain(abstractCustomerType.GetDeleteStoredProcedureMappings(), m => m.IncludesDerivedTypes != false);
                Assert.Equal(
                    "SpecialCustomer_Delete",
                    specialCustomerType.GetDeleteStoredProcedureMappings().Single(m => m.IncludesDerivedTypes == true).StoreStoredProcedure
                        .Name);

                Assert.Null(baseDeleteSproc.Schema);
                Assert.Equal(
                    [
                        nameof(AbstractBase),
                        nameof(AbstractCustomer),
                        nameof(Customer),
                        nameof(SpecialCustomer),
                        nameof(ExtraSpecialCustomer)
                    ],
                    baseDeleteSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

                Assert.Equal(
                    ["DeleteId"],
                    baseDeleteSproc.Parameters.Select(m => m.Name));

                Assert.Empty(baseDeleteSproc.ResultColumns.Select(m => m.Name));
                Assert.Equal(baseDeleteSproc.ResultColumns, baseDeleteSproc.Columns);

                Assert.Equal(3, specialCustomerType.GetInsertStoredProcedureMappings().Count());
                Assert.Null(specialCustomerType.GetInsertStoredProcedureMappings().First().IsSplitEntityTypePrincipal);
                Assert.False(specialCustomerType.GetInsertStoredProcedureMappings().First().IncludesDerivedTypes);
                Assert.Null(specialCustomerType.GetInsertStoredProcedureMappings().Last().IsSplitEntityTypePrincipal);
                Assert.True(specialCustomerType.GetInsertStoredProcedureMappings().Last().IncludesDerivedTypes);

                Assert.Equal("SpecialCustomer_Insert", specialCustomerInsertSproc.Name);
                Assert.Single(specialCustomerInsertSproc.ResultColumns);
                Assert.Equal(4, specialCustomerInsertSproc.Parameters.Count());

                Assert.Null(
                    specialCustomerInsertSproc.EntityTypeMappings.Single(m => m.TypeBase == specialCustomerType).IsSharedTablePrincipal);

                var specialtyInsertParameter =
                    specialCustomerInsertSproc.Parameters.Single(c => c.Name == nameof(SpecialCustomer.Specialty));

                Assert.False(specialtyInsertParameter.IsNullable);

                var specialtyProperty = specialtyInsertParameter.PropertyMappings.First().Property;

                Assert.Equal(
                    RelationalStrings.PropertyNotMappedToTable(
                        nameof(SpecialCustomer.Specialty), nameof(SpecialCustomer), "Customer_Insert"),
                    Assert.Throws<InvalidOperationException>(() =>
                            specialtyProperty.IsColumnNullable(
                                StoreObjectIdentifier.InsertStoredProcedure(customerInsertSproc.Name, customerInsertSproc.Schema)))
                        .Message);

                var abstractStringParameter =
                    specialCustomerInsertSproc.Parameters.Single(c => c.Name == nameof(AbstractCustomer.AbstractString));
                Assert.False(abstractStringParameter.IsNullable);
                Assert.Equal(2, abstractStringParameter.PropertyMappings.Count);

                var abstractStringProperty = abstractStringParameter.PropertyMappings.First().Property;
                Assert.Equal(2, abstractStringProperty.GetInsertStoredProcedureParameterMappings().Count());
                Assert.Equal(
                    [
                        StoreObjectIdentifier.InsertStoredProcedure(specialCustomerInsertSproc.Name, specialCustomerInsertSproc.Schema)
                    ],
                    abstractStringProperty.GetMappedStoreObjects(StoreObjectType.InsertStoredProcedure));

                var extraSpecialCustomerInsertSproc =
                    extraSpecialCustomerType.GetInsertStoredProcedureMappings().Select(t => t.StoreStoredProcedure)
                        .First(t => t.Name == "ExtraSpecialCustomer_Insert");

                var idPropertyInsertParameter = baseInsertSproc.FindParameter(idProperty)!;
                var idPropertyInsertParameterMapping = idProperty.GetInsertStoredProcedureParameterMappings().First();
                Assert.Same(idPropertyInsertParameter, baseInsertSproc.FindParameter("InsertId"));
                Assert.Same(idPropertyInsertParameter, idPropertyInsertParameterMapping.Column);
                Assert.Equal("InsertId", idPropertyInsertParameter.Name);
                Assert.Equal("default_int_mapping", idPropertyInsertParameter.StoreType);
                Assert.False(idPropertyInsertParameter.IsNullable);
                Assert.Same(baseInsertSproc, idPropertyInsertParameter.StoredProcedure);
                Assert.Same(idPropertyInsertParameter.StoredProcedure, idPropertyInsertParameter.Table);
                Assert.Same(idPropertyInsertParameterMapping, idPropertyInsertParameter.FindParameterMapping(abstractBaseType));

                Assert.Equal(2, idProperty.GetInsertStoredProcedureResultColumnMappings().Count());
                Assert.Equal(10, idProperty.GetInsertStoredProcedureParameterMappings().Count());
                Assert.Equal(
                    [
                        StoreObjectIdentifier.InsertStoredProcedure(baseInsertSproc.Name, baseInsertSproc.Schema),
                        StoreObjectIdentifier.InsertStoredProcedure(customerInsertSproc.Name, customerInsertSproc.Schema),
                        StoreObjectIdentifier.InsertStoredProcedure(specialCustomerInsertSproc.Name, specialCustomerInsertSproc.Schema),
                        StoreObjectIdentifier.InsertStoredProcedure(
                            extraSpecialCustomerInsertSproc.Name, extraSpecialCustomerInsertSproc.Schema)
                    ],
                    idProperty.GetMappedStoreObjects(StoreObjectType.InsertStoredProcedure));

                var extraSpecialCustomerUpdateSproc =
                    extraSpecialCustomerType.GetUpdateStoredProcedureMappings().Select(t => t.StoreStoredProcedure)
                        .First(t => t.Name == "ExtraSpecialCustomer_Update");

                var idPropertyUpdateParameter = baseUpdateSproc.FindParameter(idProperty)!;
                var idPropertyUpdateParameterMapping = idProperty.GetUpdateStoredProcedureParameterMappings().First();
                Assert.Same(idPropertyUpdateParameter, baseUpdateSproc.FindParameter("UpdateId"));
                Assert.Same(idPropertyUpdateParameter, idPropertyUpdateParameterMapping.StoreParameter);
                Assert.Equal("UpdateId", idPropertyUpdateParameter.Name);
                Assert.Equal("default_int_mapping", idPropertyUpdateParameter.StoreType);
                Assert.Equal(ParameterDirection.Input, idPropertyUpdateParameter.Direction);
                Assert.False(idPropertyUpdateParameter.IsNullable);
                Assert.Same(baseUpdateSproc, idPropertyUpdateParameter.StoredProcedure);
                Assert.Same(idPropertyUpdateParameter.StoredProcedure, idPropertyUpdateParameter.Table);
                Assert.Same(idPropertyUpdateParameterMapping, idPropertyUpdateParameter.FindParameterMapping(abstractBaseType));

                Assert.Empty(idProperty.GetUpdateStoredProcedureResultColumnMappings());
                Assert.Equal(12, idProperty.GetUpdateStoredProcedureParameterMappings().Count());
                Assert.Equal(
                    [
                        StoreObjectIdentifier.UpdateStoredProcedure(baseUpdateSproc.Name, baseUpdateSproc.Schema),
                        StoreObjectIdentifier.UpdateStoredProcedure(customerUpdateSproc.Name, customerUpdateSproc.Schema),
                        StoreObjectIdentifier.UpdateStoredProcedure(specialCustomerUpdateSproc.Name, specialCustomerUpdateSproc.Schema),
                        StoreObjectIdentifier.UpdateStoredProcedure(
                            extraSpecialCustomerUpdateSproc.Name, extraSpecialCustomerUpdateSproc.Schema)
                    ],
                    idProperty.GetMappedStoreObjects(StoreObjectType.UpdateStoredProcedure));

                var extraSpecialCustomerDeleteSproc =
                    extraSpecialCustomerType.GetDeleteStoredProcedureMappings().Select(t => t.StoreStoredProcedure)
                        .First(t => t.Name == "ExtraSpecialCustomer_Delete");

                var idPropertyDeleteParameter = baseDeleteSproc.FindParameter(idProperty)!;
                var idPropertyDeleteParameterMapping = idProperty.GetDeleteStoredProcedureParameterMappings().First();
                Assert.Same(idPropertyDeleteParameter, baseDeleteSproc.FindParameter("DeleteId"));
                Assert.Same(idPropertyDeleteParameter, idPropertyDeleteParameterMapping.StoreParameter);
                Assert.Equal("DeleteId", idPropertyDeleteParameter.Name);
                Assert.Equal("default_int_mapping", idPropertyDeleteParameter.StoreType);
                Assert.Equal(ParameterDirection.Input, idPropertyDeleteParameter.Direction);
                Assert.False(idPropertyDeleteParameter.IsNullable);
                Assert.Same(baseDeleteSproc, idPropertyDeleteParameter.StoredProcedure);
                Assert.Same(idPropertyDeleteParameter.StoredProcedure, idPropertyDeleteParameter.Table);
                Assert.Same(idPropertyDeleteParameterMapping, idPropertyDeleteParameter.FindParameterMapping(abstractBaseType));

                Assert.Equal(12, idProperty.GetDeleteStoredProcedureParameterMappings().Count());
                Assert.Equal(
                    [
                        StoreObjectIdentifier.DeleteStoredProcedure(baseDeleteSproc.Name, baseDeleteSproc.Schema),
                        StoreObjectIdentifier.DeleteStoredProcedure(customerDeleteSproc.Name, customerDeleteSproc.Schema),
                        StoreObjectIdentifier.DeleteStoredProcedure(specialCustomerDeleteSproc.Name, specialCustomerDeleteSproc.Schema),
                        StoreObjectIdentifier.DeleteStoredProcedure(
                            extraSpecialCustomerDeleteSproc.Name, extraSpecialCustomerDeleteSproc.Schema)
                    ],
                    idProperty.GetMappedStoreObjects(StoreObjectType.DeleteStoredProcedure));
            }
            else // Non-TPT
            {
                var specialCustomerInsertMapping = specialCustomerType.GetInsertStoredProcedureMappings().Single();
                Assert.Null(specialCustomerInsertMapping.IsSplitEntityTypePrincipal);

                var specialtyParameter = specialCustomerInsertSproc.Parameters.Single(c => c.Name == nameof(SpecialCustomer.Specialty));

                if (mapping == Mapping.TPH)
                {
                    var baseInsertMapping = abstractBaseType.GetInsertStoredProcedureMappings().Single();
                    Assert.True(baseInsertMapping.IncludesDerivedTypes);
                    Assert.Same(abstractBaseType.GetInsertStoredProcedure(), baseInsertMapping.StoredProcedure);

                    Assert.Equal(
                        ["Discriminator", "SpecialtyAk"],
                        baseInsertMapping.ParameterMappings.Select(m => m.Property.Name));

                    Assert.Equal(
                        [nameof(AbstractBase.Id)],
                        baseInsertMapping.ResultColumnMappings.Select(m => m.Property.Name));
                    Assert.Equal(baseInsertMapping.ResultColumnMappings, baseInsertMapping.ColumnMappings);

                    var baseInsertSproc = baseInsertMapping.StoreStoredProcedure;
                    Assert.Equal("AbstractBase_Insert", baseInsertSproc.Name);
                    Assert.Same(baseInsertSproc, customerInsertSproc);
                    Assert.Same(baseInsertSproc, abstractBaseType.GetInsertStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseInsertSproc, abstractCustomerType.GetInsertStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseInsertSproc, specialCustomerType.GetInsertStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseInsertSproc, baseInsertMapping.Table);
                    Assert.Null(baseInsertSproc.Schema);
                    Assert.Equal(
                        [
                            nameof(AbstractBase),
                            nameof(AbstractCustomer),
                            nameof(Customer),
                            nameof(SpecialCustomer),
                            nameof(ExtraSpecialCustomer)
                        ],
                        baseInsertSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

                    Assert.Equal(
                        [
                            "Discriminator",
                            nameof(SpecialCustomer.Specialty),
                            nameof(SpecialCustomer.RelatedCustomerSpecialty),
                            "SpecialtyAk",
                            "AnotherRelatedCustomerId",
                            nameof(Customer.EnumValue),
                            nameof(Customer.Name),
                            nameof(Customer.SomeShort),
                            nameof(AbstractCustomer.AbstractString)
                        ],
                        baseInsertSproc.Parameters.Select(m => m.Name));

                    Assert.Equal(["InsertId"], baseInsertSproc.ResultColumns.Select(m => m.Name));
                    Assert.Equal(baseInsertSproc.ResultColumns, baseInsertSproc.Columns);

                    Assert.True(specialCustomerInsertMapping.IncludesDerivedTypes);
                    Assert.Same(customerUpdateSproc, specialCustomerUpdateSproc);

                    Assert.Equal(5, specialCustomerInsertSproc.EntityTypeMappings.Count());
                    Assert.Null(specialCustomerInsertSproc.EntityTypeMappings.First().IsSharedTablePrincipal);
                    Assert.Null(specialCustomerInsertSproc.EntityTypeMappings.Last().IsSharedTablePrincipal);

                    Assert.Single(specialCustomerInsertSproc.Columns);
                    Assert.Equal(9, specialCustomerInsertSproc.Parameters.Count());

                    var baseUpdateMapping = abstractBaseType.GetUpdateStoredProcedureMappings().Single();
                    Assert.True(baseUpdateMapping.IncludesDerivedTypes);
                    Assert.Same(abstractBaseType.GetUpdateStoredProcedure(), baseUpdateMapping.StoredProcedure);

                    Assert.Equal(
                        [nameof(AbstractBase.Id)],
                        baseUpdateMapping.ParameterMappings.Select(m => m.Property.Name));

                    Assert.Empty(
                        baseUpdateMapping.ResultColumnMappings.Select(m => m.Property.Name));
                    Assert.Equal(baseUpdateMapping.ResultColumnMappings, baseUpdateMapping.ColumnMappings);

                    var baseUpdateSproc = baseUpdateMapping.StoreStoredProcedure;
                    Assert.Equal("AbstractBase_Update", baseUpdateSproc.Name);
                    Assert.Same(baseUpdateSproc, customerUpdateSproc);
                    Assert.Same(baseUpdateSproc, abstractBaseType.GetUpdateStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseUpdateSproc, abstractCustomerType.GetUpdateStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseUpdateSproc, specialCustomerType.GetUpdateStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseUpdateSproc, baseUpdateMapping.Table);
                    Assert.Null(baseUpdateSproc.Schema);
                    Assert.Equal(
                        [
                            nameof(AbstractBase),
                            nameof(AbstractCustomer),
                            nameof(Customer),
                            nameof(SpecialCustomer),
                            nameof(ExtraSpecialCustomer)
                        ],
                        baseUpdateSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

                    Assert.Equal(
                        [
                            "UpdateId",
                            nameof(SpecialCustomer.Specialty),
                            nameof(SpecialCustomer.RelatedCustomerSpecialty),
                            "AnotherRelatedCustomerId",
                            nameof(Customer.EnumValue),
                            nameof(Customer.Name),
                            nameof(Customer.SomeShort),
                            nameof(AbstractCustomer.AbstractString)
                        ],
                        baseUpdateSproc.Parameters.Select(m => m.Name));

                    Assert.Empty(baseUpdateSproc.ResultColumns.Select(m => m.Name));
                    Assert.Equal(baseUpdateSproc.ResultColumns, baseUpdateSproc.Columns);

                    var baseDeleteMapping = abstractBaseType.GetDeleteStoredProcedureMappings().Single();
                    Assert.True(baseDeleteMapping.IncludesDerivedTypes);
                    Assert.Same(abstractBaseType.GetDeleteStoredProcedure(), baseDeleteMapping.StoredProcedure);

                    Assert.Equal(
                        [nameof(AbstractBase.Id)],
                        baseDeleteMapping.ParameterMappings.Select(m => m.Property.Name));

                    Assert.Empty(
                        baseDeleteMapping.ResultColumnMappings.Select(m => m.Property.Name));
                    Assert.Equal(baseDeleteMapping.ResultColumnMappings, baseDeleteMapping.ColumnMappings);

                    var baseDeleteSproc = baseDeleteMapping.StoreStoredProcedure;
                    Assert.Equal("AbstractBase_Delete", baseDeleteSproc.Name);
                    Assert.Same(baseDeleteSproc, customerDeleteSproc);
                    Assert.Same(baseDeleteSproc, abstractBaseType.GetDeleteStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseDeleteSproc, abstractCustomerType.GetDeleteStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseDeleteSproc, specialCustomerType.GetDeleteStoredProcedureMappings().Single().StoreStoredProcedure);
                    Assert.Same(baseDeleteSproc, baseDeleteMapping.Table);
                    Assert.Null(baseDeleteSproc.Schema);
                    Assert.Equal(
                        [
                            nameof(AbstractBase),
                            nameof(AbstractCustomer),
                            nameof(Customer),
                            nameof(SpecialCustomer),
                            nameof(ExtraSpecialCustomer)
                        ],
                        baseDeleteSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));

                    Assert.Equal(
                        ["DeleteId"],
                        baseDeleteSproc.Parameters.Select(m => m.Name));

                    Assert.Empty(baseDeleteSproc.ResultColumns.Select(m => m.Name));
                    Assert.Equal(baseDeleteSproc.ResultColumns, baseDeleteSproc.Columns);

                    Assert.True(specialCustomerInsertMapping.IncludesDerivedTypes);
                    Assert.Same(customerInsertSproc, specialCustomerInsertSproc);

                    Assert.Equal(5, specialCustomerInsertSproc.EntityTypeMappings.Count());
                    Assert.Null(specialCustomerInsertSproc.EntityTypeMappings.First().IsSharedTablePrincipal);
                    Assert.Null(specialCustomerInsertSproc.EntityTypeMappings.Last().IsSharedTablePrincipal);

                    Assert.Single(specialCustomerInsertSproc.Columns);
                    Assert.Equal(9, specialCustomerInsertSproc.Parameters.Count());

                    Assert.True(specialtyParameter.IsNullable);

                    var abstractStringColumn =
                        specialCustomerInsertSproc.Parameters.Single(c => c.Name == nameof(AbstractCustomer.AbstractString));
                    Assert.True(specialtyParameter.IsNullable);
                    Assert.Equal(2, specialtyParameter.PropertyMappings.Count);

                    var abstractStringProperty = abstractStringColumn.PropertyMappings.First().Property;
                    Assert.Equal(3, abstractStringProperty.GetInsertStoredProcedureParameterMappings().Count());
                    Assert.Equal(
                        [StoreObjectIdentifier.InsertStoredProcedure(customerInsertSproc.Name, customerInsertSproc.Schema)],
                        abstractStringProperty.GetMappedStoreObjects(StoreObjectType.InsertStoredProcedure));

                    var idPropertyInsertColumn = baseInsertSproc.FindResultColumn(idProperty)!;
                    var idPropertyInsertColumnMapping = idProperty.GetInsertStoredProcedureResultColumnMappings().First();
                    Assert.Same(idPropertyInsertColumn, baseInsertSproc.FindResultColumn("InsertId"));
                    Assert.Same(idPropertyInsertColumn, idPropertyInsertColumnMapping.Column);
                    Assert.Equal("InsertId", idPropertyInsertColumn.Name);
                    Assert.Equal("default_int_mapping", idPropertyInsertColumn.StoreType);
                    Assert.False(idPropertyInsertColumn.IsNullable);
                    Assert.Same(baseInsertSproc, idPropertyInsertColumn.StoredProcedure);
                    Assert.Same(idPropertyInsertColumn.StoredProcedure, idPropertyInsertColumn.Table);
                    Assert.Same(idPropertyInsertColumnMapping, idPropertyInsertColumn.FindColumnMapping(abstractBaseType));

                    Assert.Empty(idProperty.GetInsertStoredProcedureParameterMappings());
                    Assert.Equal(5, idProperty.GetInsertStoredProcedureResultColumnMappings().Count());
                    Assert.Equal(
                        [StoreObjectIdentifier.InsertStoredProcedure(customerInsertSproc.Name, customerInsertSproc.Schema)],
                        idProperty.GetMappedStoreObjects(StoreObjectType.InsertStoredProcedure));

                    var idPropertyUpdateParameter = baseUpdateSproc.FindParameter(idProperty)!;
                    var idPropertyUpdateParameterMapping = idProperty.GetUpdateStoredProcedureParameterMappings().First();
                    Assert.Same(idPropertyUpdateParameter, baseUpdateSproc.FindParameter("UpdateId"));
                    Assert.Same(idPropertyUpdateParameter, idPropertyUpdateParameterMapping.StoreParameter);
                    Assert.Equal("UpdateId", idPropertyUpdateParameter.Name);
                    Assert.Equal("default_int_mapping", idPropertyUpdateParameter.StoreType);
                    Assert.Equal(ParameterDirection.Input, idPropertyUpdateParameter.Direction);
                    Assert.False(idPropertyUpdateParameter.IsNullable);
                    Assert.Same(baseUpdateSproc, idPropertyUpdateParameter.StoredProcedure);
                    Assert.Same(idPropertyUpdateParameter.StoredProcedure, idPropertyUpdateParameter.Table);
                    Assert.Same(idPropertyUpdateParameterMapping, idPropertyUpdateParameter.FindParameterMapping(abstractBaseType));

                    Assert.Empty(idProperty.GetUpdateStoredProcedureResultColumnMappings());
                    Assert.Equal(5, idProperty.GetUpdateStoredProcedureParameterMappings().Count());
                    Assert.Equal(
                        [StoreObjectIdentifier.UpdateStoredProcedure(customerUpdateSproc.Name, customerUpdateSproc.Schema)],
                        idProperty.GetMappedStoreObjects(StoreObjectType.UpdateStoredProcedure));

                    var idPropertyDeleteParameter = baseDeleteSproc.FindParameter(idProperty)!;
                    var idPropertyDeleteParameterMapping = idProperty.GetDeleteStoredProcedureParameterMappings().First();
                    Assert.Same(idPropertyDeleteParameter, baseDeleteSproc.FindParameter("DeleteId"));
                    Assert.Same(idPropertyDeleteParameter, idPropertyDeleteParameterMapping.StoreParameter);
                    Assert.Equal("DeleteId", idPropertyDeleteParameter.Name);
                    Assert.Equal("default_int_mapping", idPropertyDeleteParameter.StoreType);
                    Assert.Equal(ParameterDirection.Input, idPropertyDeleteParameter.Direction);
                    Assert.False(idPropertyDeleteParameter.IsNullable);
                    Assert.Same(baseDeleteSproc, idPropertyDeleteParameter.StoredProcedure);
                    Assert.Same(idPropertyDeleteParameter.StoredProcedure, idPropertyDeleteParameter.Table);
                    Assert.Same(idPropertyDeleteParameterMapping, idPropertyDeleteParameter.FindParameterMapping(abstractBaseType));

                    Assert.Equal(5, idProperty.GetDeleteStoredProcedureParameterMappings().Count());
                    Assert.Equal(
                        [StoreObjectIdentifier.DeleteStoredProcedure(customerDeleteSproc.Name, customerDeleteSproc.Schema)],
                        idProperty.GetMappedStoreObjects(StoreObjectType.DeleteStoredProcedure));
                }
                else // TPC
                {
                    Assert.Null(abstractBaseType.GetInsertStoredProcedure());
                    Assert.Null(abstractBaseType.GetUpdateStoredProcedure());
                    Assert.Null(abstractBaseType.GetDeleteStoredProcedure());

                    Assert.Equal("Customer_Insert", customerInsertSproc.Name);
                    Assert.Null(abstractCustomerType.GetInsertStoredProcedure());
                    Assert.Equal("SpecialCustomer_Insert", specialCustomerType.GetInsertStoredProcedure()!.Name);

                    Assert.False(specialCustomerInsertMapping.IncludesDerivedTypes);
                    Assert.NotSame(customerInsertSproc, specialCustomerInsertSproc);

                    Assert.Equal("Customer_Insert", customerInsertSproc.Name);
                    Assert.Empty(abstractCustomerType.GetInsertStoredProcedureMappings());
                    Assert.Equal(
                        "SpecialCustomer_Insert",
                        specialCustomerType.GetInsertStoredProcedureMappings().Single().StoreStoredProcedure
                            .Name);

                    Assert.Null(customerInsertSproc.Schema);
                    Assert.Equal(
                        [nameof(Customer)],
                        customerInsertSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));
                    Assert.Null(customerInsertSproc.EntityTypeMappings.Single().IsSharedTablePrincipal);
                    Assert.Null(customerInsertSproc.EntityTypeMappings.Single().IsSplitEntityTypePrincipal);

                    Assert.Equal(
                        ["InsertId", nameof(Customer.EnumValue), nameof(Customer.Name), nameof(Customer.SomeShort), "SpecialtyAk"],
                        customerInsertSproc.Parameters.Select(m => m.Name));

                    Assert.Empty(customerInsertSproc.ResultColumns.Select(m => m.Name));

                    Assert.Equal("Customer_Update", customerUpdateSproc.Name);
                    Assert.Empty(abstractCustomerType.GetUpdateStoredProcedureMappings());
                    Assert.Equal(
                        "SpecialCustomer_Update",
                        specialCustomerType.GetUpdateStoredProcedureMappings().Single().StoreStoredProcedure
                            .Name);
                    Assert.Null(customerUpdateSproc.Schema);
                    Assert.Equal(
                        [nameof(Customer)],
                        customerUpdateSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));
                    Assert.Null(customerUpdateSproc.EntityTypeMappings.Single().IsSharedTablePrincipal);
                    Assert.Null(customerUpdateSproc.EntityTypeMappings.Single().IsSplitEntityTypePrincipal);

                    Assert.Equal(
                        ["UpdateId", nameof(Customer.EnumValue), nameof(Customer.Name), nameof(Customer.SomeShort)],
                        customerUpdateSproc.Parameters.Select(m => m.Name));

                    Assert.Empty(customerUpdateSproc.ResultColumns.Select(m => m.Name));

                    Assert.Equal("Customer_Delete", customerDeleteSproc.Name);
                    Assert.Empty(abstractCustomerType.GetDeleteStoredProcedureMappings());
                    Assert.Equal(
                        "SpecialCustomer_Delete",
                        specialCustomerType.GetDeleteStoredProcedureMappings().Single().StoreStoredProcedure
                            .Name);
                    Assert.Null(customerDeleteSproc.Schema);
                    Assert.Equal(
                        [nameof(Customer)],
                        customerDeleteSproc.EntityTypeMappings.Select(m => m.TypeBase.DisplayName()));
                    Assert.Null(customerDeleteSproc.EntityTypeMappings.Single().IsSharedTablePrincipal);
                    Assert.Null(customerDeleteSproc.EntityTypeMappings.Single().IsSplitEntityTypePrincipal);

                    Assert.Equal(
                        ["DeleteId"],
                        customerDeleteSproc.Parameters.Select(m => m.Name));

                    Assert.Empty(customerDeleteSproc.ResultColumns.Select(m => m.Name));

                    Assert.Single(specialCustomerInsertSproc.EntityTypeMappings);

                    var abstractStringInsertParameter = specialCustomerInsertSproc.Parameters
                        .Single(c => c.Name == nameof(AbstractCustomer.AbstractString));
                    Assert.False(specialtyParameter.IsNullable);

                    var extraSpecialCustomerInsertSproc =
                        extraSpecialCustomerType.GetInsertStoredProcedureMappings().Select(t => t.StoreStoredProcedure)
                            .First(t => t.Name == "ExtraSpecialCustomer_Insert");

                    Assert.Single(extraSpecialCustomerInsertSproc.EntityTypeMappings);

                    var idPropertyInsertColumn = customerInsertSproc.FindParameter(idProperty)!;
                    var idPropertyInsertColumnMapping = idProperty.GetInsertStoredProcedureParameterMappings().First();
                    Assert.Same(idPropertyInsertColumn, customerInsertSproc.FindParameter("InsertId"));
                    Assert.Same(idPropertyInsertColumn, idPropertyInsertColumnMapping.Column);
                    Assert.Equal("InsertId", idPropertyInsertColumn.Name);
                    Assert.Equal("default_int_mapping", idPropertyInsertColumn.StoreType);
                    Assert.False(idPropertyInsertColumn.IsNullable);
                    Assert.Same(customerInsertSproc, idPropertyInsertColumn.StoredProcedure);
                    Assert.Same(idPropertyInsertColumn.StoredProcedure, idPropertyInsertColumn.Table);
                    Assert.Same(idPropertyInsertColumnMapping, idPropertyInsertColumn.FindColumnMapping(abstractBaseType));

                    Assert.Empty(idProperty.GetInsertStoredProcedureResultColumnMappings());
                    Assert.Equal(3, idProperty.GetInsertStoredProcedureParameterMappings().Count());
                    Assert.Equal(
                        [
                            StoreObjectIdentifier.InsertStoredProcedure(customerInsertSproc.Name, customerInsertSproc.Schema),
                            StoreObjectIdentifier.InsertStoredProcedure(
                                specialCustomerInsertSproc.Name, specialCustomerInsertSproc.Schema),
                            StoreObjectIdentifier.InsertStoredProcedure(
                                extraSpecialCustomerInsertSproc.Name, extraSpecialCustomerInsertSproc.Schema)
                        ],
                        idProperty.GetMappedStoreObjects(StoreObjectType.InsertStoredProcedure));

                    var extraSpecialCustomerUpdateSproc =
                        extraSpecialCustomerType.GetUpdateStoredProcedureMappings().Select(t => t.StoreStoredProcedure)
                            .First(t => t.Name == "ExtraSpecialCustomer_Update");

                    Assert.Single(extraSpecialCustomerUpdateSproc.EntityTypeMappings);

                    var idPropertyUpdateParameter = customerUpdateSproc.FindParameter(idProperty)!;
                    var idPropertyUpdateParameterMapping = idProperty.GetUpdateStoredProcedureParameterMappings().First();
                    Assert.Same(idPropertyUpdateParameter, customerUpdateSproc.FindParameter("UpdateId"));
                    Assert.Same(idPropertyUpdateParameter, idPropertyUpdateParameterMapping.StoreParameter);
                    Assert.Equal("UpdateId", idPropertyUpdateParameter.Name);
                    Assert.Equal("default_int_mapping", idPropertyUpdateParameter.StoreType);
                    Assert.Equal(ParameterDirection.Input, idPropertyUpdateParameter.Direction);
                    Assert.False(idPropertyUpdateParameter.IsNullable);
                    Assert.Same(customerUpdateSproc, idPropertyUpdateParameter.StoredProcedure);
                    Assert.Same(idPropertyUpdateParameter.StoredProcedure, idPropertyUpdateParameter.Table);
                    Assert.Same(idPropertyUpdateParameterMapping, idPropertyUpdateParameter.FindParameterMapping(abstractBaseType));

                    Assert.Empty(idProperty.GetUpdateStoredProcedureResultColumnMappings());
                    Assert.Equal(3, idProperty.GetUpdateStoredProcedureParameterMappings().Count());
                    Assert.Equal(
                        [
                            StoreObjectIdentifier.UpdateStoredProcedure(customerUpdateSproc.Name, customerUpdateSproc.Schema),
                            StoreObjectIdentifier.UpdateStoredProcedure(
                                specialCustomerUpdateSproc.Name, specialCustomerUpdateSproc.Schema),
                            StoreObjectIdentifier.UpdateStoredProcedure(
                                extraSpecialCustomerUpdateSproc.Name, extraSpecialCustomerUpdateSproc.Schema)
                        ],
                        idProperty.GetMappedStoreObjects(StoreObjectType.UpdateStoredProcedure));

                    var extraSpecialCustomerDeleteSproc =
                        extraSpecialCustomerType.GetDeleteStoredProcedureMappings().Select(t => t.StoreStoredProcedure)
                            .First(t => t.Name == "ExtraSpecialCustomer_Delete");

                    Assert.Single(extraSpecialCustomerDeleteSproc.EntityTypeMappings);

                    var idPropertyDeleteParameter = customerDeleteSproc.FindParameter(idProperty)!;
                    var idPropertyDeleteParameterMapping = idProperty.GetDeleteStoredProcedureParameterMappings().First();
                    Assert.Same(idPropertyDeleteParameter, customerDeleteSproc.FindParameter("DeleteId"));
                    Assert.Same(idPropertyDeleteParameter, idPropertyDeleteParameterMapping.StoreParameter);
                    Assert.Equal("DeleteId", idPropertyDeleteParameter.Name);
                    Assert.Equal("default_int_mapping", idPropertyDeleteParameter.StoreType);
                    Assert.Equal(ParameterDirection.Input, idPropertyDeleteParameter.Direction);
                    Assert.False(idPropertyDeleteParameter.IsNullable);
                    Assert.Same(customerDeleteSproc, idPropertyDeleteParameter.StoredProcedure);
                    Assert.Same(idPropertyDeleteParameter.StoredProcedure, idPropertyDeleteParameter.Table);
                    Assert.Same(idPropertyDeleteParameterMapping, idPropertyDeleteParameter.FindParameterMapping(abstractBaseType));

                    Assert.Equal(3, idProperty.GetDeleteStoredProcedureParameterMappings().Count());
                    Assert.Equal(
                        [
                            StoreObjectIdentifier.DeleteStoredProcedure(customerDeleteSproc.Name, customerDeleteSproc.Schema),
                            StoreObjectIdentifier.DeleteStoredProcedure(
                                specialCustomerDeleteSproc.Name, specialCustomerDeleteSproc.Schema),
                            StoreObjectIdentifier.DeleteStoredProcedure(
                                extraSpecialCustomerDeleteSproc.Name, extraSpecialCustomerDeleteSproc.Schema)
                        ],
                        idProperty.GetMappedStoreObjects(StoreObjectType.DeleteStoredProcedure));
                }
            }
        }

        private IRelationalModel CreateTestModel(
            bool mapToTables = false,
            bool mapToViews = false,
            bool mapToSprocs = false,
            Mapping mapping = Mapping.TPH)
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<AbstractBase>(cb =>
            {
                if (mapping != Mapping.TPC)
                {
                    if (mapToViews)
                    {
                        cb.ToView("BaseView", "viewSchema");
                    }

                    if (mapToTables)
                    {
                        cb.ToTable(_ => { });
                    }

                    if (mapToSprocs)
                    {
                        if (mapping == Mapping.TPH)
                        {
                            cb
                                .InsertUsingStoredProcedure(s => s
                                    .HasResultColumn(b => b.Id, p => p.HasName("InsertId"))
                                    .HasParameter("Discriminator")
                                    .HasParameter((SpecialCustomer c) => c.Specialty)
                                    .HasParameter((SpecialCustomer c) => c.RelatedCustomerSpecialty)
                                    .HasParameter("SpecialtyAk")
                                    .HasParameter("AnotherRelatedCustomerId")
                                    .HasParameter((Customer c) => c.EnumValue)
                                    .HasParameter((Customer c) => c.Name)
                                    .HasParameter((Customer c) => c.SomeShort)
                                    .HasParameter((AbstractCustomer c) => c.AbstractString))
                                .UpdateUsingStoredProcedure(s => s
                                    .HasOriginalValueParameter(b => b.Id, p => p.HasName("UpdateId"))
                                    .HasParameter((SpecialCustomer c) => c.Specialty)
                                    .HasParameter((SpecialCustomer c) => c.RelatedCustomerSpecialty)
                                    .HasParameter("AnotherRelatedCustomerId")
                                    .HasParameter((Customer c) => c.EnumValue)
                                    .HasParameter((Customer c) => c.Name)
                                    .HasParameter((Customer c) => c.SomeShort)
                                    .HasParameter((AbstractCustomer c) => c.AbstractString))
                                .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id, p => p.HasName("DeleteId")));
                        }
                        else
                        {
                            cb
                                .InsertUsingStoredProcedure(s => s
                                    .HasParameter(b => b.Id, p => p.IsOutput().HasName("InsertId"))
                                    .HasParameter("SpecialtyAk"))
                                .UpdateUsingStoredProcedure(s => s
                                    .HasOriginalValueParameter(b => b.Id, p => p.HasName("UpdateId"))
                                    .HasOriginalValueParameter("SpecialtyAk"))
                                .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id, p => p.HasName("DeleteId")));
                        }
                    }
                }

                if (mapping == Mapping.TPC)
                {
                    cb.UseTpcMappingStrategy();
                }
                else if (mapping == Mapping.TPT
                         && !mapToTables
                         && !mapToViews)
                {
                    cb.UseTptMappingStrategy();
                }

                var tag = cb.ComplexProperty(c => c.Tag);
                if (mapping == Mapping.TPC)
                {
                    tag.Property(t => t.Name).HasColumnName("Tag_Name");
                }

                tag.IsRequired();

                // TODO: Don't map it on the base #19811
                cb.Property<string>("SpecialtyAk");
            });

            modelBuilder.Entity<Customer>(cb =>
            {
                if (mapping != Mapping.TPH)
                {
                    if (mapToViews)
                    {
                        cb.ToView("CustomerView", "viewSchema");
                    }

                    if (mapToTables)
                    {
                        cb.ToTable("Customer");
                    }

                    if (mapToSprocs)
                    {
                        cb
                            .InsertUsingStoredProcedure(s => s
                                .HasParameter(c => c.Id, p => p.HasName("InsertId"))
                                .HasParameter(c => c.EnumValue)
                                .HasParameter(c => c.Name)
                                .HasParameter(c => c.SomeShort))
                            .UpdateUsingStoredProcedure(s => s
                                .HasOriginalValueParameter(b => b.Id, p => p.HasName("UpdateId"))
                                .HasParameter(c => c.EnumValue)
                                .HasParameter(c => c.Name)
                                .HasParameter(c => c.SomeShort))
                            .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id, p => p.HasName("DeleteId")));

                        if (mapping == Mapping.TPC)
                        {
                            cb.InsertUsingStoredProcedure(s => s.HasParameter("SpecialtyAk"));
                        }
                    }
                }
            });

            modelBuilder.Entity<AbstractCustomer>(cb =>
            {
                if (mapping == Mapping.TPT)
                {
                    cb.ToView(null);
                    cb.ToTable((string?)null);
                }
            });

            modelBuilder.Entity<SpecialCustomer>(cb =>
            {
                if (mapping != Mapping.TPH)
                {
                    if (mapToViews)
                    {
                        cb.ToView("SpecialCustomerView");
                    }

                    if (mapToTables)
                    {
                        cb.ToTable("SpecialCustomer", "SpecialSchema");
                    }
                }

                if (mapToSprocs)
                {
                    if (mapping == Mapping.TPC)
                    {
                        cb
                            .InsertUsingStoredProcedure(s => s
                                .HasParameter(b => b.Id, p => p.HasName("InsertId"))
                                .HasParameter(c => c.Specialty)
                                .HasParameter(c => c.RelatedCustomerSpecialty)
                                .HasParameter("AnotherRelatedCustomerId")
                                .HasParameter("SpecialtyAk")
                                .HasParameter(c => c.EnumValue)
                                .HasParameter(c => c.Name)
                                .HasParameter(c => c.SomeShort)
                                .HasParameter(c => c.AbstractString))
                            .UpdateUsingStoredProcedure(s => s
                                .HasOriginalValueParameter(b => b.Id, p => p.HasName("UpdateId"))
                                .HasParameter(c => c.Specialty)
                                .HasParameter(c => c.RelatedCustomerSpecialty)
                                .HasParameter("AnotherRelatedCustomerId")
                                .HasParameter(c => c.EnumValue)
                                .HasParameter(c => c.Name)
                                .HasParameter(c => c.SomeShort)
                                .HasParameter(c => c.AbstractString))
                            .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id, p => p.HasName("DeleteId")));
                    }
                    else if (mapping == Mapping.TPT)
                    {
                        cb
                            .InsertUsingStoredProcedure(s => s
                                .HasResultColumn(b => b.Id, p => p.HasName("InsertId"))
                                .HasParameter(c => c.Specialty)
                                .HasParameter(c => c.RelatedCustomerSpecialty)
                                .HasParameter("AnotherRelatedCustomerId")
                                .HasParameter(c => c.AbstractString))
                            .UpdateUsingStoredProcedure(s => s
                                .HasOriginalValueParameter(b => b.Id, p => p.HasName("UpdateId"))
                                .HasParameter(c => c.Specialty)
                                .HasParameter(c => c.RelatedCustomerSpecialty)
                                .HasParameter("AnotherRelatedCustomerId")
                                .HasParameter(c => c.AbstractString))
                            .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id, p => p.HasName("DeleteId")));
                    }
                }

                cb.Property(s => s.Specialty).IsRequired();

                if (cb.Metadata.GetTableName() != null)
                {
                    cb.ToTable(tb => tb.HasCheckConstraint("Specialty", "[Specialty] IN ('Specialist', 'Generalist')"));
                }

                cb.HasOne(c => c.RelatedCustomer).WithOne()
                    .HasForeignKey<SpecialCustomer>(c => c.RelatedCustomerSpecialty)
                    .HasPrincipalKey<SpecialCustomer>("SpecialtyAk"); // TODO: Use the derived one, #2611

                cb.HasOne<SpecialCustomer>().WithOne()
                    .HasForeignKey<SpecialCustomer>("AnotherRelatedCustomerId");

                if (mapping == Mapping.TPC)
                {
                    cb.Ignore(c => c.Details);
                }
                else
                {
                    cb.OwnsOne(c => c.Details).Property(d => d.Address).IsRequired();
                    cb.Navigation(c => c.Details).IsRequired();

                    if (mapping == Mapping.TPT)
                    {
                        if (mapToViews)
                        {
                            cb.OwnsOne(c => c.Details, cdb => cdb.ToView("SpecialCustomerView"));
                        }

                        if (mapToTables)
                        {
                            cb.OwnsOne(c => c.Details, cdb => cdb.ToTable("SpecialCustomer", "SpecialSchema"));
                        }
                    }

                    if (mapToSprocs)
                    {
                        cb.OwnsOne(
                            c => c.Details, cdb => cdb
                                .InsertUsingStoredProcedure(
                                    "CustomerDetailsInsert", s => s
                                        .HasParameter("SpecialCustomerId")
                                        .HasParameter(b => b.BirthDay)
                                        .HasParameter(b => b.Address))
                                .UpdateUsingStoredProcedure(
                                    "CustomerDetailsUpdate", s => s
                                        .HasOriginalValueParameter("SpecialCustomerId")
                                        .HasParameter(b => b.BirthDay)
                                        .HasParameter(b => b.Address))
                                .DeleteUsingStoredProcedure(
                                    "CustomerDetailsDelete", s => s
                                        .HasOriginalValueParameter("SpecialCustomerId")));
                    }
                }
            });

            modelBuilder.Entity<ExtraSpecialCustomer>(cb =>
            {
                if (mapping != Mapping.TPH)
                {
                    if (mapToViews)
                    {
                        cb.ToView("ExtraSpecialCustomerView");
                    }

                    if (mapToTables)
                    {
                        cb.ToTable("ExtraSpecialCustomer", "ExtraSpecialSchema");
                    }

                    if (mapToSprocs)
                    {
                        if (mapping == Mapping.TPC)
                        {
                            cb
                                .InsertUsingStoredProcedure(s => s
                                    .HasParameter(b => b.Id, p => p.HasName("InsertId"))
                                    .HasParameter(c => c.Specialty)
                                    .HasParameter(c => c.RelatedCustomerSpecialty)
                                    .HasParameter("AnotherRelatedCustomerId")
                                    .HasParameter("SpecialtyAk")
                                    .HasParameter(c => c.EnumValue)
                                    .HasParameter(c => c.Name)
                                    .HasParameter(c => c.SomeShort)
                                    .HasParameter(c => c.AbstractString))
                                .UpdateUsingStoredProcedure(s => s
                                    .HasOriginalValueParameter(b => b.Id, p => p.HasName("UpdateId"))
                                    .HasParameter(c => c.Specialty)
                                    .HasParameter(c => c.RelatedCustomerSpecialty)
                                    .HasParameter("AnotherRelatedCustomerId")
                                    .HasParameter(c => c.EnumValue)
                                    .HasParameter(c => c.Name)
                                    .HasParameter(c => c.SomeShort)
                                    .HasParameter(c => c.AbstractString))
                                .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id, p => p.HasName("DeleteId")));
                        }
                        else if (mapping == Mapping.TPT)
                        {
                            cb
                                .InsertUsingStoredProcedure(s => s.HasParameter(b => b.Id))
                                .UpdateUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id))
                                .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id));
                        }
                    }
                }

                if (mapping == Mapping.TPC)
                {
                    cb.OwnsOne(c => c.Details).Property(d => d.Address).IsRequired();
                    cb.Navigation(c => c.Details).IsRequired();

                    if (mapToViews)
                    {
                        cb.OwnsOne(c => c.Details, cdb => cdb.ToView("ExtraSpecialCustomerView"));
                    }

                    if (mapToTables)
                    {
                        cb.OwnsOne(c => c.Details, cdb => cdb.ToTable("ExtraSpecialCustomer", "ExtraSpecialSchema"));
                    }

                    if (mapToSprocs)
                    {
                        cb.OwnsOne(
                            c => c.Details, cdb => cdb
                                .InsertUsingStoredProcedure(
                                    "CustomerDetailsInsert", s => s
                                        .HasParameter("ExtraSpecialCustomerId")
                                        .HasParameter(b => b.BirthDay)
                                        .HasParameter(b => b.Address))
                                .UpdateUsingStoredProcedure(
                                    "CustomerDetailsUpdate", s => s
                                        .HasOriginalValueParameter("ExtraSpecialCustomerId")
                                        .HasParameter(b => b.BirthDay)
                                        .HasParameter(b => b.Address))
                                .DeleteUsingStoredProcedure(
                                    "CustomerDetailsDelete", s => s
                                        .HasOriginalValueParameter("ExtraSpecialCustomerId")));
                    }
                }
            });

            modelBuilder.Entity<Order>(ob =>
            {
                ob.Ignore(o => o.Addresses);
                ob.Property(o => o.OrderDate).HasColumnName("OrderDate");
                ob.Property(o => o.AlternateId).HasColumnName("AlternateId");

                ob.HasAlternateKey(o => o.AlternateId).HasName("AK_AlternateId");
                ob.HasOne(o => o.DateDetails).WithOne()
                    .HasForeignKey<Order>(o => o.OrderDate).HasPrincipalKey<DateDetails>(o => o.Date)
                    .HasConstraintName("FK_DateDetails");

                ob.ComplexProperty(
                    c => c.ComplexProperty, b =>
                    {
                        b.Property(c => c.Number).HasColumnName("ComplexProperty_Number");
                        b.Property(c => c.Value).HasColumnName("ComplexProperty_Value");
                    });

                ob.HasIndex(o => o.OrderDate).HasDatabaseName("IX_OrderDate");

                if (mapToSprocs)
                {
                    ob
                        .InsertUsingStoredProcedure(s => s
                            .HasResultColumn(c => c.Id)
                            .HasParameter(c => c.AlternateId)
                            .HasParameter(c => c.CustomerId)
                            .HasParameter(c => c.OrderDate))
                        .UpdateUsingStoredProcedure(s => s
                            .HasOriginalValueParameter(c => c.Id)
                            .HasParameter(c => c.CustomerId)
                            .HasParameter(c => c.OrderDate))
                        .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(b => b.Id));
                }

                ob.OwnsOne(
                    o => o.Details, odb =>
                    {
                        odb.Property(od => od.OrderDate).HasColumnName("OrderDate");
                        var alternateId = odb.Property(o => o.AlternateId).HasColumnName("AlternateId").Metadata;

                        odb.OwnedEntityType.AddKey([alternateId]);
                        // Issue #20948
                        //odb.HasAlternateKey(o => o.AlternateId);
                        odb.HasOne(od => od.DateDetails).WithOne()
                            .HasForeignKey<OrderDetails>(o => o.OrderDate).HasPrincipalKey<DateDetails>(o => o.Date);

                        if (mapToSprocs)
                        {
                            odb
                                .InsertUsingStoredProcedure(
                                    "OrderDetails_Insert", s => s
                                        .HasParameter(c => c.OrderId)
                                        .HasParameter(c => c.AlternateId)
                                        .HasParameter(c => c.Active)
                                        .HasParameter(c => c.OrderDate))
                                .UpdateUsingStoredProcedure(
                                    "OrderDetails_Update", s => s
                                        .HasOriginalValueParameter(c => c.OrderId)
                                        .HasParameter(c => c.Active)
                                        .HasParameter(c => c.OrderDate))
                                .DeleteUsingStoredProcedure(
                                    "OrderDetails_Delete", s => s
                                        .HasOriginalValueParameter(b => b.OrderId));

                            odb.OwnsOne(
                                od => od.BillingAddress, bab => bab
                                    .InsertUsingStoredProcedure(
                                        "BillingAddress_Insert", s => s
                                            .HasParameter(c => c.City)
                                            .HasParameter(c => c.Street)
                                            .HasParameter("OrderDetailsOrderId"))
                                    .UpdateUsingStoredProcedure(
                                        "BillingAddress_Update", s => s
                                            .HasParameter(c => c.City)
                                            .HasParameter(c => c.Street)
                                            .HasOriginalValueParameter("OrderDetailsOrderId"))
                                    .DeleteUsingStoredProcedure(
                                        "BillingAddress_Delete", s => s
                                            .HasOriginalValueParameter("OrderDetailsOrderId")));

                            odb.OwnsOne(
                                od => od.ShippingAddress, sab => sab
                                    .InsertUsingStoredProcedure(
                                        "ShippingAddress_Insert", s => s
                                            .HasParameter("OrderDetailsOrderId")
                                            .HasParameter(c => c.City)
                                            .HasParameter(c => c.Street))
                                    .UpdateUsingStoredProcedure(
                                        "ShippingAddress_Update", s => s
                                            .HasOriginalValueParameter("OrderDetailsOrderId")
                                            .HasParameter(c => c.City)
                                            .HasParameter(c => c.Street))
                                    .DeleteUsingStoredProcedure(
                                        "ShippingAddress_Delete", s => s
                                            .HasOriginalValueParameter("OrderDetailsOrderId")));
                        }
                        else
                        {
                            odb.OwnsOne(od => od.BillingAddress);
                            odb.OwnsOne(od => od.ShippingAddress);
                        }

                        odb.Navigation(od => od.BillingAddress).IsRequired();
                        odb.Navigation(od => od.ShippingAddress).IsRequired();
                    });

                if (mapToViews)
                {
                    ob.ToView("OrderView", "viewSchema");
                }

                if (mapToTables)
                {
                    ob.ToTable("Order");
                }

                if (mapToTables || !mapToViews)
                {
                    ob.ToTable(o => o.HasTrigger("Order_Trigger"));
                }
            });

            modelBuilder.Entity<DateDetails>(db =>
            {
                db.HasKey(d => d.Date);

                if (mapToViews)
                {
                    db.ToView("DateDetailsView", "viewSchema");
                }

                if (mapToTables)
                {
                    db.ToTable("DateDetails");
                }
            });

            return Finalize(modelBuilder);
        }

        [Theory, InlineData(true), InlineData(false)]
        public void Can_use_relational_model_with_entity_splitting_and_table_splitting_on_both_fragments(bool mapToViews)
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Ignore<AbstractCustomer>();
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Tag>(); //#31248

            modelBuilder.Entity<SpecialCustomer>(cb =>
            {
                cb.Ignore(c => c.Orders);
                cb.Ignore(c => c.RelatedCustomer);

                if (mapToViews)
                {
                    cb.ToView(
                        "CustomerView", tb => tb.Property(c => c.AbstractString));

                    cb.SplitToView(
                        "CustomerDetailsView", tb =>
                        {
                            tb.Property(c => c.AbstractString);
                            tb.Property(c => c.Specialty);
                            tb.Property(c => c.RelatedCustomerSpecialty);
                        });
                }
                else
                {
                    cb.ToTable(
                        "Customer", tb => tb.Property(c => c.AbstractString));

                    cb.SplitToTable(
                        "CustomerDetails", tb =>
                        {
                            tb.Property(c => c.AbstractString);
                            tb.Property(c => c.Specialty);
                            tb.Property(c => c.RelatedCustomerSpecialty);
                        });
                }

                cb.OwnsOne(
                    c => c.Details, db =>
                    {
                        if (mapToViews)
                        {
                            db.ToView("CustomerView");

                            db.SplitToView(
                                "CustomerDetailsView", tb => tb.Property(d => d.BirthDay));
                        }
                        else
                        {
                            db.SplitToTable(
                                "CustomerDetails", tb => tb.Property(d => d.BirthDay));
                        }

                        db.Property("SpecialCustomerId").HasColumnName("Id");
                    });
                cb.Navigation(c => c.Details).IsRequired();
            });

            var model = Finalize(modelBuilder);
            var customerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;

            var detailsNavigation = customerType.FindNavigation(nameof(SpecialCustomer.Details))!;
            var detailsType = detailsNavigation.TargetEntityType;

            Assert.Equal(2, model.Model.GetEntityTypes().Count());
            if (mapToViews)
            {
                Assert.Empty(model.Tables);
                Assert.Equal(2, model.Views.Count());

                var customerView = model.Views.Single(t => t.Name == "CustomerView");

                Assert.Equal(2, customerView.EntityTypeMappings.Count());

                var customerMapping = customerView.EntityTypeMappings.First();
                Assert.True(customerMapping.IsSharedTablePrincipal);
                Assert.True(customerMapping.IsSplitEntityTypePrincipal);
                var detailsMapping = customerView.EntityTypeMappings.Last();
                Assert.False(detailsMapping.IsSharedTablePrincipal);
                Assert.True(detailsMapping.IsSplitEntityTypePrincipal);

                var customerDetailsView = model.Views.Single(t => t.Name == "CustomerDetailsView");

                Assert.Equal(
                    [customerView, customerDetailsView],
                    customerType.GetViewMappings().Select(m => m.View));

                Assert.Equal(2, customerDetailsView.EntityTypeMappings.Count());

                var customerSplitMapping = customerDetailsView.EntityTypeMappings.First();
                Assert.True(customerSplitMapping.IsSharedTablePrincipal);
                Assert.False(customerSplitMapping.IsSplitEntityTypePrincipal);
                var detailsSplitMapping = customerDetailsView.EntityTypeMappings.Last();
                Assert.False(detailsSplitMapping.IsSharedTablePrincipal);
                Assert.False(detailsSplitMapping.IsSplitEntityTypePrincipal);

                Assert.Equal(
                    [customerView, customerDetailsView],
                    detailsType.GetViewMappings().Select(m => m.View));

                Assert.Equal(
                    ["AbstractString", "Details_Address", "EnumValue", "Id", "Name", "SomeShort"],
                    customerView.Columns.Select(t => t.Name));

                Assert.Equal(
                    ["AbstractString", "Details_BirthDay", "Id", "RelatedCustomerSpecialty", "Specialty"],
                    customerDetailsView.Columns.Select(t => t.Name));
            }
            else
            {
                Assert.Empty(model.Views);
                Assert.Equal(2, model.Tables.Count());

                var customerTable = model.Tables.Single(t => t.Name == "Customer");

                Assert.Equal(2, customerTable.EntityTypeMappings.Count());

                var customerMapping = customerTable.EntityTypeMappings.First();
                Assert.True(customerMapping.IsSharedTablePrincipal);
                Assert.True(customerMapping.IsSplitEntityTypePrincipal);
                var detailsMapping = customerTable.EntityTypeMappings.Last();
                Assert.False(detailsMapping.IsSharedTablePrincipal);
                Assert.True(detailsMapping.IsSplitEntityTypePrincipal);

                var customerDetailsTable = model.Tables.Single(t => t.Name == "CustomerDetails");

                Assert.Equal(
                    [customerTable, customerDetailsTable],
                    customerType.GetTableMappings().Select(m => m.Table));

                Assert.Equal(2, customerDetailsTable.EntityTypeMappings.Count());

                var customerSplitMapping = customerDetailsTable.EntityTypeMappings.First();
                Assert.True(customerSplitMapping.IsSharedTablePrincipal);
                Assert.False(customerSplitMapping.IsSplitEntityTypePrincipal);
                var detailsSplitMapping = customerDetailsTable.EntityTypeMappings.Last();
                Assert.False(detailsSplitMapping.IsSharedTablePrincipal);
                Assert.False(detailsSplitMapping.IsSplitEntityTypePrincipal);

                Assert.Equal(
                    [customerTable, customerDetailsTable],
                    detailsType.GetTableMappings().Select(m => m.Table));

                Assert.Single(customerTable.UniqueConstraints);
                Assert.Empty(customerTable.ForeignKeyConstraints);
                Assert.Empty(customerTable.Indexes);
                Assert.Empty(customerTable.GetRowInternalForeignKeys(customerType));
                Assert.Single(customerTable.GetRowInternalForeignKeys(detailsType));
                Assert.Equal(
                    ["Id", "AbstractString", "Details_Address", "EnumValue", "Name", "SomeShort"],
                    customerTable.Columns.Select(t => t.Name));

                Assert.Single(customerDetailsTable.UniqueConstraints);
                var fkConstraint = customerDetailsTable.ForeignKeyConstraints.Single();
                Assert.Empty(customerDetailsTable.Indexes);
                Assert.Empty(customerDetailsTable.GetRowInternalForeignKeys(customerType));
                Assert.Single(customerDetailsTable.GetRowInternalForeignKeys(detailsType));
                Assert.Equal(
                    ["Id", "AbstractString", "Details_BirthDay", "RelatedCustomerSpecialty", "Specialty"],
                    customerDetailsTable.Columns.Select(t => t.Name));

                Assert.Equal(2, fkConstraint.MappedForeignKeys.Count());
                Assert.All(
                    fkConstraint.MappedForeignKeys,
                    fk =>
                    {
                        Assert.True(fk.IsUnique);
                        Assert.True(fk.IsRequired);
                        Assert.True(fk.IsRequiredDependent);
                    });
            }
        }

        [Fact]
        public void Can_use_relational_model_with_entity_splitting_and_table_splitting_on_main_fragments()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Ignore<AbstractCustomer>();
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Tag>(); //#31248

            modelBuilder.Entity<SpecialCustomer>(cb =>
            {
                cb.Ignore(c => c.Orders);
                cb.Ignore(c => c.RelatedCustomer);

                cb.ToTable(
                    "Customer", tb => tb.Property(c => c.AbstractString));

                cb.SplitToTable(
                    "CustomerSpecialty", tb =>
                    {
                        tb.Property(c => c.AbstractString);
                        tb.Property(c => c.Specialty);
                        tb.Property(c => c.RelatedCustomerSpecialty);
                    });

                cb.OwnsOne(
                    c => c.Details, db =>
                    {
                        db.SplitToTable(
                            "CustomerDetails", tb => tb.Property(d => d.BirthDay));
                        db.Property("SpecialCustomerId").HasColumnName("Id");
                    });
                cb.Navigation(c => c.Details).IsRequired();
            });

            var model = Finalize(modelBuilder);
            var customerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;

            var detailsNavigation = customerType.FindNavigation(nameof(SpecialCustomer.Details))!;
            var detailsType = detailsNavigation.TargetEntityType;

            Assert.Equal(2, model.Model.GetEntityTypes().Count());
            Assert.Empty(model.Views);
            Assert.Equal(3, model.Tables.Count());

            var customerTable = model.Tables.Single(t => t.Name == "Customer");

            Assert.Equal(2, customerTable.EntityTypeMappings.Count());

            var customerMapping = customerTable.EntityTypeMappings.First();
            Assert.True(customerMapping.IsSharedTablePrincipal);
            Assert.True(customerMapping.IsSplitEntityTypePrincipal);
            var detailsMapping = customerTable.EntityTypeMappings.Last();
            Assert.False(detailsMapping.IsSharedTablePrincipal);
            Assert.True(detailsMapping.IsSplitEntityTypePrincipal);

            var customerDetailsTable = model.Tables.Single(t => t.Name == "CustomerDetails");

            Assert.Equal(
                [customerTable, customerDetailsTable],
                detailsType.GetTableMappings().Select(m => m.Table));

            var detailsSplitMapping = customerDetailsTable.EntityTypeMappings.Single();
            Assert.Null(detailsSplitMapping.IsSharedTablePrincipal);
            Assert.False(detailsSplitMapping.IsSplitEntityTypePrincipal);

            var customerSpecialtyTable = model.Tables.Single(t => t.Name == "CustomerSpecialty");

            Assert.Equal(
                [customerTable, customerSpecialtyTable],
                customerType.GetTableMappings().Select(m => m.Table));

            var customerSplitMapping = customerSpecialtyTable.EntityTypeMappings.Single();
            Assert.Null(customerSplitMapping.IsSharedTablePrincipal);
            Assert.False(customerSplitMapping.IsSplitEntityTypePrincipal);

            Assert.Single(customerTable.UniqueConstraints);
            Assert.Empty(customerTable.ForeignKeyConstraints);
            Assert.Empty(customerTable.Indexes);
            Assert.Empty(customerTable.GetRowInternalForeignKeys(customerType));
            Assert.Single(customerTable.GetRowInternalForeignKeys(detailsType));
            Assert.Equal(
                ["Id", "AbstractString", "Details_Address", "EnumValue", "Name", "SomeShort"],
                customerTable.Columns.Select(t => t.Name));

            Assert.Single(customerDetailsTable.UniqueConstraints);
            var detailsFkConstraint = customerDetailsTable.ForeignKeyConstraints.Single();
            Assert.Empty(customerDetailsTable.Indexes);
            Assert.Empty(customerDetailsTable.GetRowInternalForeignKeys(detailsType));
            Assert.Equal(
                ["Id", "BirthDay"],
                customerDetailsTable.Columns.Select(t => t.Name));

            var detailsFk = detailsFkConstraint.MappedForeignKeys.Single();

            Assert.True(detailsFk.IsUnique);
            Assert.True(detailsFk.IsRequired);
            Assert.True(detailsFk.IsRequiredDependent);

            Assert.Single(customerSpecialtyTable.UniqueConstraints);
            var specialtyFkConstraint = customerSpecialtyTable.ForeignKeyConstraints.Single();
            Assert.Empty(customerSpecialtyTable.Indexes);
            Assert.Empty(customerSpecialtyTable.GetRowInternalForeignKeys(customerType));
            Assert.Equal(
                ["Id", "AbstractString", "RelatedCustomerSpecialty", "Specialty"],
                customerSpecialtyTable.Columns.Select(t => t.Name));

            var specialtyFk = specialtyFkConstraint.MappedForeignKeys.Single();

            Assert.True(specialtyFk.IsUnique);
            Assert.True(specialtyFk.IsRequired);
            Assert.True(specialtyFk.IsRequiredDependent);
        }

        [Fact]
        public void Can_use_relational_model_with_entity_splitting_and_table_splitting_on_leaf_and_main_fragments()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Ignore<AbstractCustomer>();
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Tag>(); //#31248

            modelBuilder.Entity<SpecialCustomer>(cb =>
            {
                cb.Ignore(c => c.Orders);
                cb.Ignore(c => c.RelatedCustomer);

                cb.ToTable(
                    "Customer", tb => tb.Property(c => c.AbstractString));

                cb.SplitToTable(
                    "CustomerDetails", tb =>
                    {
                        tb.Property(c => c.AbstractString);
                        tb.Property(c => c.Specialty);
                        tb.Property(c => c.RelatedCustomerSpecialty);
                    });

                cb.OwnsOne(
                    c => c.Details, db =>
                    {
                        db.ToTable("CustomerDetails");

                        db.SplitToTable(
                            "Details", tb => tb.Property(d => d.BirthDay));
                        db.Property("SpecialCustomerId").HasColumnName("Id");
                    });
                cb.Navigation(c => c.Details).IsRequired();
            });

            var model = Finalize(modelBuilder);
            var customerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;

            var detailsNavigation = customerType.FindNavigation(nameof(SpecialCustomer.Details))!;
            var detailsType = detailsNavigation.TargetEntityType;

            Assert.Equal(2, model.Model.GetEntityTypes().Count());
            Assert.Empty(model.Views);
            Assert.Equal(3, model.Tables.Count());

            var customerTable = model.Tables.Single(t => t.Name == "Customer");

            var customerMapping = customerTable.EntityTypeMappings.Single();
            Assert.Null(customerMapping.IsSharedTablePrincipal);
            Assert.True(customerMapping.IsSplitEntityTypePrincipal);

            var customerDetailsTable = model.Tables.Single(t => t.Name == "CustomerDetails");

            Assert.Equal(
                [customerTable, customerDetailsTable],
                customerType.GetTableMappings().Select(m => m.Table));

            Assert.Equal(2, customerDetailsTable.EntityTypeMappings.Count());

            var customerSplitMapping = customerDetailsTable.EntityTypeMappings.First();
            Assert.True(customerSplitMapping.IsSharedTablePrincipal);
            Assert.False(customerSplitMapping.IsSplitEntityTypePrincipal);
            var detailsMapping = customerDetailsTable.EntityTypeMappings.Last();
            Assert.False(detailsMapping.IsSharedTablePrincipal);
            Assert.True(detailsMapping.IsSplitEntityTypePrincipal);

            var detailsTable = model.Tables.Single(t => t.Name == "Details");

            Assert.Equal(
                [customerDetailsTable, detailsTable],
                detailsType.GetTableMappings().Select(m => m.Table));

            var detailsSplitMapping = detailsTable.EntityTypeMappings.Single();
            Assert.Null(detailsSplitMapping.IsSharedTablePrincipal);
            Assert.False(detailsSplitMapping.IsSplitEntityTypePrincipal);

            Assert.Single(customerTable.UniqueConstraints);
            Assert.Empty(customerTable.ForeignKeyConstraints);
            Assert.Empty(customerTable.Indexes);
            Assert.Empty(customerTable.GetRowInternalForeignKeys(customerType));
            Assert.Equal(
                ["Id", "AbstractString", "EnumValue", "Name", "SomeShort"],
                customerTable.Columns.Select(t => t.Name));

            Assert.Single(customerDetailsTable.UniqueConstraints);
            var customerDetailsFkConstraint = customerDetailsTable.ForeignKeyConstraints.Single();
            Assert.Empty(customerDetailsTable.Indexes);
            Assert.Empty(customerDetailsTable.GetRowInternalForeignKeys(customerType));
            Assert.Single(customerDetailsTable.GetRowInternalForeignKeys(detailsType));
            Assert.Equal(
                ["Id", "AbstractString", "Details_Address", "RelatedCustomerSpecialty", "Specialty"],
                customerDetailsTable.Columns.Select(t => t.Name));

            Assert.Equal(2, customerDetailsFkConstraint.MappedForeignKeys.Count());

            var customerFk = customerDetailsFkConstraint.MappedForeignKeys.First();

            Assert.True(customerFk.IsUnique);
            Assert.True(customerFk.IsRequired);
            Assert.True(customerFk.IsRequiredDependent);
            Assert.Same(customerType, customerFk.DeclaringEntityType);

            var customerDetailsFk = customerDetailsFkConstraint.MappedForeignKeys.Last();

            Assert.True(customerDetailsFk.IsUnique);
            Assert.True(customerDetailsFk.IsRequired);
            Assert.True(customerDetailsFk.IsRequiredDependent);
            Assert.Same(detailsType, customerDetailsFk.DeclaringEntityType);

            Assert.Single(detailsTable.UniqueConstraints);
            var detailsFkConstraint = detailsTable.ForeignKeyConstraints.Single();
            Assert.Empty(detailsTable.Indexes);
            Assert.Empty(detailsTable.GetRowInternalForeignKeys(detailsType));
            Assert.Equal(
                ["Id", "BirthDay"],
                detailsTable.Columns.Select(t => t.Name));

            var detailsFk = detailsFkConstraint.MappedForeignKeys.Last();

            Assert.True(detailsFk.IsUnique);
            Assert.True(detailsFk.IsRequired);
            Assert.True(detailsFk.IsRequiredDependent);
            Assert.Same(detailsType, detailsFk.DeclaringEntityType);
        }

        [Fact]
        public void Can_use_relational_model_with_keyless_TPH()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Ignore<Tag>();

            modelBuilder.Entity<Customer>(cb =>
            {
                cb.Ignore(c => c.Orders);
                cb.ToView("CustomerView");
            });

            modelBuilder.Entity<SpecialCustomer>(cb =>
            {
                cb.Ignore(c => c.Details);
                cb.Property(s => s.Specialty).IsRequired();
            });

            var model = Finalize(modelBuilder);

            Assert.Equal(2, model.Model.GetEntityTypes().Count());
            Assert.Empty(model.Tables);
            Assert.Single(model.Views);

            var customerType = model.Model.FindEntityType(typeof(Customer))!;
            Assert.NotNull(customerType.FindDiscriminatorProperty());

            var customerView = customerType.GetViewMappings().Single().View;
            Assert.Equal("CustomerView", customerView.Name);

            var specialCustomerType = model.Model.FindEntityType(typeof(SpecialCustomer))!;

            var specialCustomerTypeMapping = specialCustomerType.GetViewMappings().Single();
            Assert.Null(specialCustomerTypeMapping.IsSplitEntityTypePrincipal);

            var specialCustomerView = specialCustomerTypeMapping.View;
            Assert.Same(customerView, specialCustomerView);

            Assert.Equal(2, specialCustomerView.EntityTypeMappings.Count());
            Assert.True(specialCustomerView.EntityTypeMappings.First().IsSharedTablePrincipal);
            Assert.False(specialCustomerView.EntityTypeMappings.Last().IsSharedTablePrincipal);

            var specialtyColumn = specialCustomerView.Columns.Single(c => c.Name == nameof(SpecialCustomer.Specialty));
            Assert.True(specialtyColumn.IsNullable);
        }

        [Fact]
        public void Can_use_relational_model_with_tables_in_different_schemas()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Ignore<Order>();
            modelBuilder.Entity<OrderDetails>(cb =>
            {
                cb.HasKey(b => b.OrderId);
                cb.OwnsOne(d => d.BillingAddress, a => a.ToTable("Details", "Billing"));
                cb.OwnsOne(d => d.ShippingAddress, a => a.ToTable("Details", "Shipping"));
                cb.OwnsOne(d => d.DateDetails, a => a.ToTable("Details", "Date"));
            });

            var model = Finalize(modelBuilder);

            Assert.Equal(4, model.Model.GetEntityTypes().Count());
            Assert.Empty(model.Views);

            var orderDetails = model.Model.FindEntityType(typeof(OrderDetails))!;
            var orderDetailsTable = orderDetails.GetTableMappings().Single().Table;
            Assert.Equal(3, orderDetailsTable.ReferencingForeignKeyConstraints.Count());
        }

        [Fact]
        public void Can_use_relational_model_with_SQL_queries()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Entity<Order>(cb =>
            {
                cb.ToSqlQuery("GetOrders()");
                cb.Ignore(c => c.Customer);
                cb.Ignore(c => c.Details);
                cb.Ignore(c => c.DateDetails);
                cb.Ignore(c => c.Addresses);

                cb.Property(c => c.AlternateId).HasColumnName("SomeName");
                cb.HasNoKey();
            });

            var model = Finalize(modelBuilder);

            Assert.Single(model.Model.GetEntityTypes());
            Assert.Single(model.Queries);
            Assert.Empty(model.Views);
            Assert.Empty(model.Tables);
            Assert.Empty(model.Functions);

            var orderType = model.Model.FindEntityType(typeof(Order))!;
            Assert.Null(orderType.FindPrimaryKey());

            var orderMapping = orderType.GetSqlQueryMappings().Single();
            Assert.Null(orderMapping.IsSharedTablePrincipal);
            Assert.Null(orderMapping.IsSplitEntityTypePrincipal);

            Assert.Null(orderMapping.IncludesDerivedTypes);
            Assert.Equal(
                [nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.Id), nameof(Order.OrderDate)],
                orderMapping.ColumnMappings.Select(m => m.Property.Name));

            var ordersQuery = orderMapping.SqlQuery;
            Assert.Equal(
                [orderType],
                ordersQuery.EntityTypeMappings.Select(m => m.TypeBase));
            Assert.Equal(
                [nameof(Order.CustomerId), nameof(Order.Id), nameof(Order.OrderDate), "SomeName"],
                ordersQuery.Columns.Select(m => m.Name));
            Assert.Equal("Microsoft.EntityFrameworkCore.Metadata.RelationalModelTest+Order.MappedSqlQuery", ordersQuery.Name);
            Assert.Null(ordersQuery.Schema);
            Assert.Equal("GetOrders()", ordersQuery.Sql);
            Assert.False(ordersQuery.IsShared);

            var orderDate = orderType.FindProperty(nameof(Order.OrderDate))!;
            Assert.Single(orderDate.GetSqlQueryColumnMappings());
            var orderDateMapping = orderMapping.ColumnMappings.Single(m => m.Property == orderDate);
            Assert.NotNull(orderDateMapping.TypeMapping);
            Assert.Equal("default_datetime_mapping", orderDateMapping.TypeMapping.StoreType);
            Assert.Same(orderMapping, orderDateMapping.SqlQueryMapping);

            var orderDateColumn = orderDateMapping.Column;
            Assert.Same(orderDateColumn, ordersQuery.FindColumn(nameof(Order.OrderDate)));
            Assert.Same(orderDateColumn, orderDate.FindColumn(StoreObjectIdentifier.SqlQuery(orderType)));
            Assert.Same(orderDateColumn, ordersQuery.FindColumn(orderDate));
            Assert.Equal([orderDate], orderDateColumn.PropertyMappings.Select(m => m.Property));
            Assert.Equal(nameof(Order.OrderDate), orderDateColumn.Name);
            Assert.Equal("default_datetime_mapping", orderDateColumn.StoreType);
            Assert.False(orderDateColumn.IsNullable);
            Assert.Same(ordersQuery, orderDateColumn.SqlQuery);

            Assert.Same(orderMapping, ordersQuery.EntityTypeMappings.Single());
        }

        private static IQueryable<Order> GetOrdersForCustomer(int id)
            => throw new NotImplementedException();

        private static IQueryable<Order> GetOrdersForCustomer(string name)
            => throw new NotImplementedException();

        private static IQueryable<Order> GetOrdersForCustomer(int id, string name)
            => throw new NotImplementedException();

        [Fact]
        public void Complex_property_container_column_type_is_used_in_relational_model()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithComplexProperty>(eb => eb.ComplexProperty(
                e => e.ComplexProperty, cb =>
                {
                    cb.ToJson("complex_data");
                    cb.HasColumnType("some_json_mapping");
                }));

            var model = Finalize(modelBuilder);

            var entityType = model.Model.FindEntityType(typeof(EntityWithComplexProperty))!;
            var complexProperty = entityType.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.Equal("some_json_mapping", complexType.GetContainerColumnType());

            var table = entityType.GetTableMappings().Single().Table;
            var column = table.Columns.Single(c => c.Name == "complex_data");
            Assert.Equal("some_json_mapping", column.StoreType);
        }

        [Fact]
        public void Complex_collection_container_column_type_is_used_in_relational_model()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithComplexCollection>(eb => eb.ComplexCollection(
                e => e.ComplexCollection, cb =>
                {
                    cb.ToJson("collection_data");
                    cb.HasColumnType("some_json_mapping");
                }));

            var model = Finalize(modelBuilder);

            var entityType = model.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
            var complexProperty = entityType.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.Equal("some_json_mapping", complexType.GetContainerColumnType());

            var table = entityType.GetTableMappings().Single().Table;
            var column = table.Columns.Single(c => c.Name == "collection_data");
            Assert.Equal("some_json_mapping", column.StoreType);
        }

        [Fact]
        public void Complex_property_gets_default_container_column_type_when_not_set_explicitly()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithComplexProperty>(eb => eb.ComplexProperty(
                e => e.ComplexProperty, cb => cb.ToJson("complex_data")));

            var model = Finalize(modelBuilder);

            var entityType = model.Model.FindEntityType(typeof(EntityWithComplexProperty))!;
            var complexProperty = entityType.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.Equal("some_json_mapping", complexType.GetContainerColumnType());

            var table = entityType.GetTableMappings().Single().Table;
            var column = table.Columns.Single(c => c.Name == "complex_data");
            Assert.Equal("some_json_mapping", column.StoreType);
        }

        [Fact]
        public void Complex_collection_gets_default_container_column_type_when_not_set_explicitly()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithComplexCollection>(eb => eb.ComplexCollection(
                e => e.ComplexCollection, cb => cb.ToJson("collection_data")));

            var model = Finalize(modelBuilder);

            var entityType = model.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
            var complexProperty = entityType.GetComplexProperties().Single();
            var complexType = complexProperty.ComplexType;

            Assert.Equal("some_json_mapping", complexType.GetContainerColumnType());

            var table = entityType.GetTableMappings().Single().Table;
            var column = table.Columns.Single(c => c.Name == "collection_data");
            Assert.Equal("some_json_mapping", column.StoreType);
        }

        [Fact]
        public void Can_use_relational_model_with_functions()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Entity<Order>(cb =>
            {
                cb.ToFunction("GetOrders");
                cb.Ignore(c => c.Customer);
                cb.Ignore(c => c.Details);
                cb.Ignore(c => c.DateDetails);
                cb.Ignore(c => c.Addresses);

                cb.Property(c => c.AlternateId).HasColumnName("SomeName");
                cb.HasNoKey();
            });

            modelBuilder.HasDbFunction(
                typeof(RelationalModelTest).GetMethod(
                    nameof(GetOrdersForCustomer), BindingFlags.NonPublic | BindingFlags.Static, [typeof(int)])!);

            modelBuilder.HasDbFunction(
                typeof(RelationalModelTest).GetMethod(
                    nameof(GetOrdersForCustomer), BindingFlags.NonPublic | BindingFlags.Static, [typeof(string)])!);

            modelBuilder.HasDbFunction(
                typeof(RelationalModelTest).GetMethod(
                    nameof(GetOrdersForCustomer), BindingFlags.NonPublic | BindingFlags.Static, [typeof(int), typeof(string)])!);

            var model = Finalize(modelBuilder);

            Assert.Single(model.Model.GetEntityTypes());
            var dbFunctions = model.Model.GetDbFunctions().ToArray();
            Assert.Equal(dbFunctions.OrderBy(f => f.ModelName, StringComparer.Ordinal), dbFunctions);
            Assert.Equal(4, model.Functions.Count());
            Assert.Empty(model.Views);
            Assert.Empty(model.Tables);

            var orderType = model.Model.FindEntityType(typeof(Order))!;
            Assert.Null(orderType.FindPrimaryKey());

            Assert.Equal(4, orderType.GetFunctionMappings().Count());
            var orderMapping = orderType.GetFunctionMappings().First();
            Assert.Null(orderMapping.IsSharedTablePrincipal);
            Assert.Null(orderMapping.IsSplitEntityTypePrincipal);
            Assert.True(orderMapping.IsDefaultFunctionMapping);

            var tvfMapping = orderType.GetFunctionMappings().Single(
                m => m.StoreFunction.Name == nameof(GetOrdersForCustomer)
                    && m.StoreFunction.Parameters.Select(p => p.StoreType).SequenceEqual(["default_int_mapping"]));
            Assert.Null(tvfMapping.IsSharedTablePrincipal);
            Assert.Null(tvfMapping.IsSplitEntityTypePrincipal);
            Assert.False(tvfMapping.IsDefaultFunctionMapping);

            var tvfMapping2 = orderType.GetFunctionMappings().Single(
                m => m.StoreFunction.Name == nameof(GetOrdersForCustomer)
                    && m.StoreFunction.Parameters.Select(p => p.StoreType).SequenceEqual(["just_string(max)"]));
            Assert.Null(tvfMapping2.IsSharedTablePrincipal);
            Assert.Null(tvfMapping2.IsSplitEntityTypePrincipal);
            Assert.False(tvfMapping2.IsDefaultFunctionMapping);

            var tvfMapping3 = orderType.GetFunctionMappings().Single(
                m => m.StoreFunction.Name == nameof(GetOrdersForCustomer)
                    && m.StoreFunction.Parameters.Select(p => p.StoreType)
                        .SequenceEqual(["default_int_mapping", "just_string(max)"]));
            Assert.Null(tvfMapping3.IsSharedTablePrincipal);
            Assert.Null(tvfMapping3.IsSplitEntityTypePrincipal);
            Assert.False(tvfMapping3.IsDefaultFunctionMapping);

            Assert.Null(orderMapping.IncludesDerivedTypes);
            Assert.Equal(
                [nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.Id), nameof(Order.OrderDate)],
                orderMapping.ColumnMappings.Select(m => m.Property.Name));

            var ordersFunction = orderMapping.StoreFunction;
            Assert.Same(ordersFunction, model.FindFunction(ordersFunction.Name, ordersFunction.Schema, []));
            Assert.Equal(
                [orderType],
                ordersFunction.EntityTypeMappings.Select(m => m.TypeBase));
            Assert.Equal(
                [nameof(Order.CustomerId), nameof(Order.Id), nameof(Order.OrderDate), "SomeName"],
                ordersFunction.Columns.Select(m => m.Name));
            Assert.Equal("GetOrders", ordersFunction.Name);
            Assert.Null(ordersFunction.Schema);
            Assert.False(ordersFunction.IsBuiltIn);
            Assert.False(ordersFunction.IsShared);
            Assert.Null(ordersFunction.ReturnType);

            var orderDate = orderType.FindProperty(nameof(Order.OrderDate))!;
            Assert.Equal(4, orderDate.GetFunctionColumnMappings().Count());
            var orderDateMapping = orderMapping.ColumnMappings.Single(m => m.Property == orderDate);
            Assert.NotNull(orderDateMapping.TypeMapping);
            Assert.Equal("default_datetime_mapping", orderDateMapping.TypeMapping.StoreType);
            Assert.Same(orderMapping, orderDateMapping.FunctionMapping);

            var orderDateColumn = orderDateMapping.Column;
            Assert.Same(orderDateColumn, ordersFunction.FindColumn(nameof(Order.OrderDate)));
            Assert.Same(orderDateColumn, orderDate.FindColumn(StoreObjectIdentifier.DbFunction(ordersFunction.Name)));
            Assert.Same(orderDateColumn, ordersFunction.FindColumn(orderDate));
            Assert.Equal([orderDate], orderDateColumn.PropertyMappings.Select(m => m.Property));
            Assert.Equal(nameof(Order.OrderDate), orderDateColumn.Name);
            Assert.Equal("default_datetime_mapping", orderDateColumn.StoreType);
            Assert.False(orderDateColumn.IsNullable);
            Assert.Same(ordersFunction, orderDateColumn.Function);

            Assert.Same(orderMapping, ordersFunction.EntityTypeMappings.Single());

            var tvfFunction = tvfMapping.StoreFunction;
            Assert.Same(tvfMapping, tvfFunction.EntityTypeMappings.Single());
            Assert.Same(tvfFunction, model.FindFunction(tvfFunction.Name, tvfFunction.Schema, ["default_int_mapping"]));
            Assert.Equal(nameof(GetOrdersForCustomer), tvfFunction.Name);
            Assert.Null(tvfFunction.Schema);
            Assert.False(tvfFunction.IsBuiltIn);
            Assert.False(tvfFunction.IsShared);
            Assert.Null(tvfFunction.ReturnType);

            var tvfDbFunction = tvfFunction.DbFunctions.Single();
            Assert.Same(tvfFunction, tvfDbFunction.StoreFunction);
            Assert.Same(model.Model.GetDbFunctions().First(f => f.Parameters.Count() == 1), tvfDbFunction);
            Assert.Same(tvfFunction.Parameters.Single(), tvfDbFunction.Parameters.Single().StoreFunctionParameter);
            Assert.Equal(tvfDbFunction.Parameters.Single().Name, tvfFunction.Parameters.Single().DbFunctionParameters.Single().Name);
            Assert.NotNull(tvfFunction.FindColumn(orderDate));

            var tvfFunction2 = tvfMapping2.StoreFunction;
            Assert.Same(tvfMapping2, tvfFunction2.EntityTypeMappings.Single());
            Assert.Same(tvfFunction2, model.FindFunction(tvfFunction2.Name, tvfFunction2.Schema, ["just_string(max)"]));
            Assert.Equal(nameof(GetOrdersForCustomer), tvfFunction2.Name);
            Assert.Null(tvfFunction2.Schema);
            Assert.False(tvfFunction2.IsBuiltIn);
            Assert.False(tvfFunction2.IsShared);
            Assert.Null(tvfFunction2.ReturnType);

            var tvfDbFunction2 = tvfFunction2.DbFunctions.Single();
            Assert.Same(tvfFunction2, tvfDbFunction2.StoreFunction);
            Assert.Same(model.Model.GetDbFunctions().First(f => f.Parameters.Count() == 1 && f.Parameters.Single().ClrType == typeof(string)), tvfDbFunction2);
            Assert.Same(tvfFunction2.Parameters.Single(), tvfDbFunction2.Parameters.Single().StoreFunctionParameter);
            Assert.Equal(tvfDbFunction2.Parameters.Single().Name, tvfFunction2.Parameters.Single().DbFunctionParameters.Single().Name);
            Assert.NotNull(tvfFunction2.FindColumn(orderDate));

            var tvfFunction3 = tvfMapping3.StoreFunction;
            Assert.Same(tvfMapping3, tvfFunction3.EntityTypeMappings.Single());
            Assert.Same(tvfFunction3, model.FindFunction(tvfFunction3.Name, tvfFunction3.Schema, ["default_int_mapping", "just_string(max)"]));
            Assert.Equal(nameof(GetOrdersForCustomer), tvfFunction3.Name);
            Assert.Equal(2, tvfFunction3.Parameters.Count());
            Assert.NotNull(tvfFunction3.FindColumn(orderDate));
        }

        [Fact]
        public void Default_mappings_does_not_share_tableBase()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Entity<SameEntityType>().HasNoKey().ToTable((string?)null);
            modelBuilder.Entity<NameSpace2.SameEntityType>().HasNoKey().ToTable((string?)null);

            var model = Finalize(modelBuilder);

            Assert.Equal(2, model.Model.GetEntityTypes().Count());
            Assert.Empty(model.Tables);
            Assert.Empty(model.Views);
            Assert.Empty(model.Functions);
            Assert.Empty(model.Queries);

            var entityType1 = model.Model.FindEntityType(typeof(SameEntityType))!;
            var entityType2 = model.Model.FindEntityType(typeof(NameSpace2.SameEntityType))!;

            var defaultMapping1 = Assert.Single(entityType1.GetDefaultMappings());
            var defaultMapping2 = Assert.Single(entityType2.GetDefaultMappings());

            Assert.NotSame(defaultMapping1, defaultMapping2);

            Assert.True(defaultMapping1.Table.Columns.Single().IsNullable);
            Assert.False(defaultMapping2.Table.Columns.Single().IsNullable);
        }

        [Fact]
        public void GetQueryMappings_returns_in_priority_order_sql_query_function_view_table()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Entity<Order>(cb =>
            {
                cb.Ignore(c => c.Customer);
                cb.Ignore(c => c.Details);
                cb.Ignore(c => c.DateDetails);
                cb.Ignore(c => c.Addresses);
                cb.HasNoKey();
            });

            var sqlQueryOnly = (IEntityType)modelBuilder.Model.AddEntityType(typeof(SameEntityType));
            modelBuilder.Entity(sqlQueryOnly.ClrType).HasNoKey().ToSqlQuery("SELECT 1 AS Id");

            // Table + view: view wins (table mappings are not returned).
            var viewAndTable = modelBuilder.Entity<NameSpace2.SameEntityType>(b => b.HasNoKey().ToView("V").ToTable("T"));

            // Function + view + table: function wins.
            modelBuilder.Ignore<Tag>();
            modelBuilder.Entity<Customer>(b =>
            {
                b.Ignore(c => c.Orders);
                b.HasNoKey();
                b.ToFunction("GetCustomers");
                b.ToView("CustomersView");
                b.ToTable("Customers");
            });

            // Table-only.
            modelBuilder.Entity<Order>(b => b.ToTable("Orders"));

            var model = Finalize(modelBuilder);

            // Table-only -> table mappings.
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var orderMappings = orderType.GetQueryMappings().ToList();
            Assert.Single(orderMappings);
            Assert.IsAssignableFrom<ITableMapping>(orderMappings[0]);

            // SqlQuery-only -> SQL query mappings.
            var sqlQueryEntity = model.Model.FindEntityType(typeof(SameEntityType))!;
            var sqlQueryMappings = sqlQueryEntity.GetQueryMappings().ToList();
            Assert.Single(sqlQueryMappings);
            Assert.IsAssignableFrom<ISqlQueryMapping>(sqlQueryMappings[0]);

            // Table + view -> view mappings win (lower-priority table mappings are not returned).
            var viewAndTableEntity = model.Model.FindEntityType(typeof(NameSpace2.SameEntityType))!;
            var viewAndTableMappings = viewAndTableEntity.GetQueryMappings().ToList();
            Assert.Single(viewAndTableMappings);
            Assert.IsAssignableFrom<IViewMapping>(viewAndTableMappings[0]);

            // Function + view + table -> function mappings win (lower-priority view/table mappings are not returned).
            var customerType = model.Model.FindEntityType(typeof(Customer))!;
            var customerMappings = customerType.GetQueryMappings().ToList();
            Assert.Single(customerMappings);
            Assert.IsAssignableFrom<IFunctionMapping>(customerMappings[0]);
        }

        [Fact]
        public void Container_column_type_is_used_for_complex_property_json_column()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithComplexProperty>()
                .ComplexProperty(
                    e => e.ComplexProperty, b =>
                    {
                        b.ToJson("complex_data");
                        b.HasColumnType("some_json_mapping");
                    });

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var table = relationalModel.Tables.Single();
            var jsonColumn = table.Columns.Single(c => c.Name == "complex_data");

            Assert.Equal("some_json_mapping", jsonColumn.StoreType);
            Assert.IsType<JsonColumn>(jsonColumn);
        }

        [Fact]
        public void Container_column_type_is_used_for_complex_collection_json_column()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithComplexCollection>()
                .ComplexCollection(
                    e => e.ComplexCollection, b =>
                    {
                        b.ToJson("collection_data");
                        b.HasColumnType("some_json_mapping");
                    });

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var table = relationalModel.Tables.Single();
            var jsonColumn = table.Columns.Single(c => c.Name == "collection_data");

            Assert.Equal("some_json_mapping", jsonColumn.StoreType);
            Assert.IsType<JsonColumn>(jsonColumn);
        }

        [Fact]
        public void Complex_property_json_column_is_nullable_in_TPH_hierarchy()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TphBaseEntity>();
            modelBuilder.Entity<EntityWithoutComplexProperty>();
            modelBuilder.Entity<TphEntityWithComplexProperty>()
                .ComplexProperty(e => e.ComplexProperty, b => b.ToJson());

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var table = relationalModel.Tables.Single();
            var jsonColumn = table.Columns.Single(c => c.Name == "ComplexProperty");

            Assert.True(jsonColumn.IsNullable);
            Assert.IsType<JsonColumn>(jsonColumn);
        }

        [Fact]
        public void Complex_property_json_column_is_not_duplicated_in_TPT_child_tables()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TptBaseEntityWithComplexProperty>()
                .UseTptMappingStrategy()
                .ComplexProperty(e => e.ComplexProperty, b => b.ToJson());
            modelBuilder.Entity<TptDerivedEntityWithoutComplexProperty>();

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var baseTable = relationalModel.Tables.Single(t => t.Name == nameof(TptBaseEntityWithComplexProperty));
            var childTable = relationalModel.Tables.Single(t => t.Name == nameof(TptDerivedEntityWithoutComplexProperty));

            // The JSON column for the base complex property must appear only in the base table
            Assert.Contains(baseTable.Columns, c => c.Name == nameof(TptBaseEntityWithComplexProperty.ComplexProperty));
            Assert.DoesNotContain(childTable.Columns, c => c.Name == nameof(TptBaseEntityWithComplexProperty.ComplexProperty));
        }

        [Fact]
        public void Complex_property_columns_are_not_duplicated_in_TPT_child_tables()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TptBaseEntityWithComplexProperty>()
                .UseTptMappingStrategy()
                .ComplexProperty(e => e.ComplexProperty);
            modelBuilder.Entity<TptDerivedEntityWithoutComplexProperty>();

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var baseTable = relationalModel.Tables.Single(t => t.Name == nameof(TptBaseEntityWithComplexProperty));
            var childTable = relationalModel.Tables.Single(t => t.Name == nameof(TptDerivedEntityWithoutComplexProperty));

            // Non-JSON complex property columns appear only on the base table.
            var valueColumnName = nameof(TptBaseEntityWithComplexProperty.ComplexProperty) + "_" + nameof(ComplexData.Value);
            var numberColumnName = nameof(TptBaseEntityWithComplexProperty.ComplexProperty) + "_" + nameof(ComplexData.Number);
            Assert.Contains(baseTable.Columns, c => c.Name == valueColumnName);
            Assert.Contains(baseTable.Columns, c => c.Name == numberColumnName);
            Assert.DoesNotContain(childTable.Columns, c => c.Name == valueColumnName);
            Assert.DoesNotContain(childTable.Columns, c => c.Name == numberColumnName);
        }

        [Fact]
        public void Complex_property_json_column_is_created_in_every_TPC_table()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TpcBaseEntityWithComplexProperty>(b =>
            {
                b.UseTpcMappingStrategy();
                b.ComplexProperty(e => e.ComplexProperty, cb => cb.ToJson());
            });
            modelBuilder.Entity<TpcDerivedEntityWithoutComplexProperty>();

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var baseTable = relationalModel.Tables.Single(t => t.Name == nameof(TpcBaseEntityWithComplexProperty));
            var derivedTable = relationalModel.Tables.Single(t => t.Name == nameof(TpcDerivedEntityWithoutComplexProperty));

            // In TPC the JSON container column appears on every concrete table.
            Assert.Contains(baseTable.Columns, c => c.Name == nameof(TpcBaseEntityWithComplexProperty.ComplexProperty));
            Assert.Contains(derivedTable.Columns, c => c.Name == nameof(TpcBaseEntityWithComplexProperty.ComplexProperty));
        }

        [Fact]
        public void GetContainerColumnName_with_StoreObjectIdentifier_resolves_per_table()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TptBaseEntityWithComplexProperty>()
                .UseTptMappingStrategy()
                .ComplexProperty(e => e.ComplexProperty, cb => cb.ToJson());
            modelBuilder.Entity<TptDerivedEntityWithoutComplexProperty>();

            var model = modelBuilder.FinalizeModel();
            var baseEntity = model.FindEntityType(typeof(TptBaseEntityWithComplexProperty))!;
            var complexProperty = baseEntity.FindComplexProperty(nameof(TptBaseEntityWithComplexProperty.ComplexProperty))!;
            var complexType = complexProperty.ComplexType;

            var baseTable = StoreObjectIdentifier.Table(nameof(TptBaseEntityWithComplexProperty));
            var childTable = StoreObjectIdentifier.Table(nameof(TptDerivedEntityWithoutComplexProperty));
            var unrelatedTable = StoreObjectIdentifier.Table("SomeOtherTable");

            Assert.Equal(nameof(TptBaseEntityWithComplexProperty.ComplexProperty), complexType.GetContainerColumnName(baseTable));
            Assert.Null(complexType.GetContainerColumnName(childTable));
            Assert.Null(complexType.GetContainerColumnName(unrelatedTable));
        }

        [Fact]
        public void GetContainerColumnName_with_StoreObjectIdentifier_returns_column_for_every_TPC_table()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TpcBaseEntityWithComplexProperty>(b =>
            {
                b.UseTpcMappingStrategy();
                b.ComplexProperty(e => e.ComplexProperty, cb => cb.ToJson());
            });
            modelBuilder.Entity<TpcDerivedEntityWithoutComplexProperty>();

            var model = modelBuilder.FinalizeModel();
            var baseEntity = model.FindEntityType(typeof(TpcBaseEntityWithComplexProperty))!;
            var complexProperty = baseEntity.FindComplexProperty(nameof(TpcBaseEntityWithComplexProperty.ComplexProperty))!;
            var complexType = complexProperty.ComplexType;

            var baseTable = StoreObjectIdentifier.Table(nameof(TpcBaseEntityWithComplexProperty));
            var derivedTable = StoreObjectIdentifier.Table(nameof(TpcDerivedEntityWithoutComplexProperty));
            var unrelatedTable = StoreObjectIdentifier.Table("SomeOtherTable");

            Assert.Equal(nameof(TpcBaseEntityWithComplexProperty.ComplexProperty), complexType.GetContainerColumnName(baseTable));
            Assert.Equal(nameof(TpcBaseEntityWithComplexProperty.ComplexProperty), complexType.GetContainerColumnName(derivedTable));
            Assert.Null(complexType.GetContainerColumnName(unrelatedTable));
        }

        [Fact]
        public void Complex_type_with_PK_property_creates_column_mapping_in_TPT_child_table()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TptBaseWithComplexTypePK>(b =>
            {
                b.UseTptMappingStrategy();
                b.ComplexProperty(e => e.Key);
                b.HasKey(e => e.Key.Id);
                b.Property(e => e.Key.Id).ValueGeneratedNever();
            });
            modelBuilder.Entity<TptDerivedWithComplexTypePK>();

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var baseTable = relationalModel.Tables.Single(t => t.Name == nameof(TptBaseWithComplexTypePK));
            var childTable = relationalModel.Tables.Single(t => t.Name == nameof(TptDerivedWithComplexTypePK));

            // The PK column for the complex-typed key must appear in both the base table and the child table.
            Assert.Contains(baseTable.Columns, c => c.Name == "Key_Id");
            Assert.Contains(childTable.Columns, c => c.Name == "Key_Id");

            // Non-key properties of the derived entity stay on the child table.
            Assert.Contains(childTable.Columns, c => c.Name == nameof(TptDerivedWithComplexTypePK.Extra));
            Assert.DoesNotContain(baseTable.Columns, c => c.Name == nameof(TptDerivedWithComplexTypePK.Extra));
        }

        [Fact]
        public void Complex_property_json_column_is_not_duplicated_in_TPT_child_views()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<TptBaseEntityWithComplexProperty>(b =>
            {
                b.UseTptMappingStrategy();
                b.ToTable(nameof(TptBaseEntityWithComplexProperty));
                b.ToView(nameof(TptBaseEntityWithComplexProperty) + "View");
                b.ComplexProperty(e => e.ComplexProperty, cb => cb.ToJson());
            });
            modelBuilder.Entity<TptDerivedEntityWithoutComplexProperty>(b =>
            {
                b.ToTable(nameof(TptDerivedEntityWithoutComplexProperty));
                b.ToView(nameof(TptDerivedEntityWithoutComplexProperty) + "View");
            });

            var model = modelBuilder.FinalizeModel();
            var relationalModel = model.GetRelationalModel();

            var baseView = relationalModel.Views.Single(v => v.Name == nameof(TptBaseEntityWithComplexProperty) + "View");
            var childView = relationalModel.Views.Single(v => v.Name == nameof(TptDerivedEntityWithoutComplexProperty) + "View");

            // The JSON column for the base complex property must appear only in the base view.
            Assert.Contains(baseView.Columns, c => c.Name == nameof(TptBaseEntityWithComplexProperty.ComplexProperty));
            Assert.DoesNotContain(childView.Columns, c => c.Name == nameof(TptBaseEntityWithComplexProperty.ComplexProperty));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Json_element_tree_is_built_for_owned_entity_json_columns(bool required)
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<Order>(cb =>
            {
                cb.Ignore(c => c.Customer);
                cb.Ignore(c => c.ComplexProperty);
                cb.Ignore(c => c.Details);

                cb.OwnsOne(c => c.DateDetails, o => o.ToJson("date_details"));
                cb.OwnsMany(c => c.Addresses, o => o.ToJson("addresses"));
                cb.Navigation(c => c.Addresses).IsRequired(required);
            });

            var model = Finalize(modelBuilder);
            var table = model.Tables.Single();

            // Validate JSON columns have JsonElement set
            var dateDetailsColumn = table.FindColumn("date_details")!;
            Assert.NotNull(dateDetailsColumn.JsonElement);
            var addressesColumnObj = table.FindColumn("addresses")!;
            Assert.NotNull(addressesColumnObj.JsonElement);

            // Validate date_details is a JSON object (reference navigation)
            var dateDetailsRoot = dateDetailsColumn.JsonElement!;
            Assert.IsType<RelationalJsonObject>(dateDetailsRoot);
            var dateDetailsObject = (IRelationalJsonObject)dateDetailsRoot;
            Assert.Null(dateDetailsRoot.PropertyName);
            Assert.True(dateDetailsRoot.IsNullable);
            Assert.Null(dateDetailsRoot.ParentElement);
            Assert.NotNull(dateDetailsRoot.ContainingColumn);
            Assert.Null(dateDetailsRoot.StoreTypeMapping);
            Assert.Equal("date_details", dateDetailsRoot.ContainingColumn.Name);
            Assert.Empty(dateDetailsRoot.Path);

            // Validate date_details has a Date property
            var dateProperty = dateDetailsObject.FindProperty("Date");
            Assert.NotNull(dateProperty);
            Assert.IsType<RelationalJsonScalar>(dateProperty);
            Assert.Equal("Date", dateProperty.PropertyName);
            Assert.False(dateProperty.IsNullable);
            Assert.Single(dateProperty.Path);
            Assert.Equal("Date", dateProperty.Path[0].PropertyName);
            Assert.Same(dateDetailsRoot, dateProperty.ParentElement);

            // Validate addresses is a JSON array (collection navigation)
            var addressesRoot = addressesColumnObj.JsonElement!;
            Assert.IsType<RelationalJsonArray>(addressesRoot);
            var addressesArray = (IRelationalJsonArray)addressesRoot;
            Assert.Null(addressesRoot.PropertyName);
            Assert.Equal(!required, addressesRoot.IsNullable);
            Assert.Null(addressesRoot.ParentElement);
            Assert.Empty(addressesRoot.Path);

            // Validate element type is an object with Street and City properties (plus shadow key/FK properties)
            var addressElement = addressesArray.ElementType;
            Assert.IsType<RelationalJsonObject>(addressElement);
            var addressObject = (IRelationalJsonObject)addressElement;
            Assert.True(addressObject.Properties.Count >= 2);

            var streetProperty = addressObject.FindProperty("Street");
            Assert.NotNull(streetProperty);
            Assert.IsType<RelationalJsonScalar>(streetProperty);

            var cityProperty = addressObject.FindProperty("City");
            Assert.NotNull(cityProperty);
            Assert.IsType<RelationalJsonScalar>(cityProperty);

            // Path through array should have 2 segments: ArrayIndex, PropertyName
            Assert.Equal(2, streetProperty.Path.Count);
            Assert.True(streetProperty.Path[0].IsArray);
            Assert.Equal("Street", streetProperty.Path[1].PropertyName);

            // Validate FindColumn with IPropertyBase
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var dateDetailsNavigation = orderType.FindNavigation(nameof(Order.DateDetails))!;
            var dateDetailsCol = table.FindColumn(dateDetailsNavigation);
            Assert.NotNull(dateDetailsCol);
            Assert.Equal("date_details", dateDetailsCol.Name);

            var addressesNavigation = orderType.FindNavigation(nameof(Order.Addresses))!;
            var addressesCol = table.FindColumn(addressesNavigation);
            Assert.NotNull(addressesCol);
            Assert.Equal("addresses", addressesCol.Name);

            // Validate GetJsonElementMappings
            var dateDetailsMappings = dateDetailsNavigation.GetJsonElementMappings().ToList();
            Assert.NotEmpty(dateDetailsMappings);
            Assert.Contains(dateDetailsMappings, m => m.Element == dateDetailsRoot);
            Assert.All(
                dateDetailsMappings, m =>
                {
                    Assert.Same(dateDetailsNavigation, m.Property);
                    Assert.NotNull(m.TableMapping);
                    Assert.Same(dateDetailsNavigation.TargetEntityType, m.TableMapping.TypeBase);
                });

            // Validate scalar property has JSON element mappings
            var dateDetailsEntityType = dateDetailsNavigation.TargetEntityType;
            var datePropertyModel = dateDetailsEntityType.FindProperty("Date")!;
            Assert.Same((RelationalTypeMapping)datePropertyModel.GetTypeMapping(), dateProperty.StoreTypeMapping);
            var datePropertyMappings = datePropertyModel.GetJsonElementMappings().ToList();
            Assert.NotEmpty(datePropertyMappings);
            Assert.All(datePropertyMappings, m => Assert.Equal("Date", m.Element.PropertyName));
        }

        [Theory, InlineData(false), InlineData(true)]
        public void Json_element_tree_is_merged_for_existing_json_columns(bool defaultMapping)
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithNestedComplexProperty>()
                .ComplexProperty(
                    e => e.ComplexProperty,
                    b => b.ToJson("complex_data"));

            var model = Finalize(modelBuilder);
            var entityType = model.Model.FindEntityType(typeof(EntityWithNestedComplexProperty))!;
            var table = defaultMapping
                ? entityType.GetDefaultMappings().Single().Table
                : model.Tables.Single();
            var jsonColumn = table.FindColumn("complex_data")!;

            var jsonObject = Assert.IsAssignableFrom<IRelationalJsonObject>(jsonColumn.JsonElement);
            var nestedObject = Assert.IsAssignableFrom<IRelationalJsonObject>(jsonObject.FindProperty("Nested"));
            Assert.NotNull(nestedObject.FindProperty("Number"));

            var complexProperty = entityType.FindComplexProperty(nameof(EntityWithNestedComplexProperty.ComplexProperty))!;
            var nestedComplexProperty = complexProperty.ComplexType.FindComplexProperty(nameof(OuterComplexData.Nested))!;

            Assert.Same(jsonColumn, table.FindColumn(complexProperty));
            Assert.Same(jsonColumn, table.FindColumn(nestedComplexProperty));
            Assert.Same(
                table,
                defaultMapping
                    ? nestedComplexProperty.ComplexType.GetDefaultMappings().Single().Table
                    : nestedComplexProperty.ComplexType.GetTableMappings().Single().Table);

            var numberProperty = nestedComplexProperty.ComplexType.FindProperty(nameof(NestedComplexData.Number))!;
            var numberMappings = numberProperty.GetJsonElementMappings().ToList();
            Assert.NotEmpty(numberMappings);
            Assert.All(numberMappings, m => Assert.Equal("Number", m.Element.PropertyName));
        }

        [Theory, InlineData(false), InlineData(true)]
        public void Json_element_tree_is_built_for_complex_property_json_columns(bool defaultMapping)
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithComplexProperty>()
                .ComplexProperty(
                    e => e.ComplexProperty, b => b.ToJson("complex_data"));

            var model = Finalize(modelBuilder);
            var entityType = model.Model.FindEntityType(typeof(EntityWithComplexProperty))!;
            var table = defaultMapping
                ? entityType.GetDefaultMappings().Single().Table
                : model.Tables.Single();

            // Validate JsonElement on column
            var jsonColumn = table.FindColumn("complex_data")!;
            Assert.NotNull(jsonColumn.JsonElement);
            var root = jsonColumn.JsonElement!;
            Assert.IsType<RelationalJsonObject>(root);
            var jsonObject = (IRelationalJsonObject)root;
            Assert.Null(root.PropertyName);
            Assert.True(root.IsNullable);
            Assert.Null(root.StoreTypeMapping);

            // Validate complex type properties are represented as JSON properties
            Assert.Equal(2, jsonObject.Properties.Count);

            // Check order preservation
            var firstProp = jsonObject.Properties[0];
            Assert.IsType<RelationalJsonScalar>(firstProp);
            var secondProp = jsonObject.Properties[1];
            Assert.IsType<RelationalJsonScalar>(secondProp);

            // Check value types
            var valueProp = jsonObject.FindProperty("Value");
            Assert.NotNull(valueProp);
            Assert.True(valueProp.IsNullable);

            var numberProp = jsonObject.FindProperty("Number");
            Assert.NotNull(numberProp);
            Assert.False(numberProp.IsNullable);

            // Validate FindColumn(IPropertyBase) with complex property
            var complexProperty = entityType.FindComplexProperty(nameof(EntityWithComplexProperty.ComplexProperty))!;
            var column = table.FindColumn(complexProperty);
            Assert.NotNull(column);
            Assert.Equal("complex_data", column.Name);
            Assert.Same(root, column.JsonElement);

            // Validate GetJsonElementMappings for complex property
            var complexMappings = complexProperty.GetJsonElementMappings().Where(m => m.TableMapping.Table == table).ToList();
            Assert.Single(complexMappings);
            Assert.Same(root, complexMappings[0].Element);

            // Validate scalar properties have mappings
            var valueProperty = complexProperty.ComplexType.FindProperty("Value")!;
            var valueMappings = valueProperty.GetJsonElementMappings().Where(m => m.TableMapping.Table == table).ToList();
            Assert.Single(valueMappings);
            Assert.Equal("Value", valueMappings[0].Element.PropertyName);
            Assert.Same((RelationalTypeMapping)valueProperty.GetTypeMapping(), valueMappings[0].Element.StoreTypeMapping);
        }

        [Fact]
        public void Json_element_tree_is_built_for_primitive_collection_columns()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<EntityWithJsonOwnedWithCollection>(eb => eb.OwnsOne(
                e => e.OwnedWithTags,
                b =>
                {
                    b.ToJson("owned_with_tags");

                    var tags = b.PrimitiveCollection(e => e.Tags);
                    tags.Metadata.SetTypeMapping(
                        new StringTypeMapping("json", null).Clone(
                            converter: new ValueConverter<List<string>, string>(v => null!, v => null!),
                            elementMapping: new StringTypeMapping("nvarchar(max)", null)));

                    var enumValues = b.PrimitiveCollection(e => e.EnumValues);
                    enumValues.Metadata.SetTypeMapping(
                        new StringTypeMapping("json", null).Clone(
                            converter: new ValueConverter<List<PrimitiveCollectionEnum>, string>(v => null!, v => null!),
                            elementMapping: new IntTypeMapping("int")));
                    enumValues.ElementType(b => b.HasConversion<int>());
                }));

            var model = Finalize(modelBuilder);
            var entityType = model.Model.FindEntityType(typeof(EntityWithJsonOwnedWithCollection))!;
            var ownedNavigation = entityType.FindNavigation(nameof(EntityWithJsonOwnedWithCollection.OwnedWithTags))!;
            var ownedType = ownedNavigation.TargetEntityType;
            var table = model.Tables.Single();
            var column = table.FindColumn("owned_with_tags")!;

            AssertPrimitiveCollectionJsonMapping(
                ownedType.FindProperty(nameof(JsonOwnedWithTags.Tags))!,
                table,
                column);

            AssertPrimitiveCollectionJsonMapping(
                ownedType.FindProperty(nameof(JsonOwnedWithTags.EnumValues))!,
                table,
                column);

            static void AssertPrimitiveCollectionJsonMapping(
                IProperty property,
                ITable table,
                IColumnBase containingColumn)
            {
                var column = table.FindColumn(property);
                Assert.NotNull(column);
                Assert.Same(containingColumn, column);

                var mappings = property.GetJsonElementMappings().ToList();
                Assert.NotEmpty(mappings);
                Assert.All(
                    mappings, m =>
                    {
                        Assert.Same(property, m.Property);
                        Assert.IsAssignableFrom<IRelationalJsonArray>(m.Element);
                    });

                var mapping = Assert.Single(mappings, m => ReferenceEquals(m.TableMapping.Table, table));
                var jsonArray = Assert.IsAssignableFrom<IRelationalJsonArray>(mapping.Element);
                var jsonElement = Assert.IsAssignableFrom<RelationalJsonScalar>(jsonArray.ElementType);

                Assert.Equal(property.Name, jsonArray.PropertyName);
                Assert.Same((RelationalTypeMapping)property.GetTypeMapping(), jsonArray.StoreTypeMapping);
                Assert.Same((RelationalTypeMapping)property.GetTypeMapping().ElementTypeMapping!, jsonElement.StoreTypeMapping);
                Assert.NotEmpty(jsonArray.Path);
                Assert.Equal(property.Name, jsonArray.Path[^1].PropertyName);
                Assert.NotEmpty(jsonElement.Path);
                Assert.True(jsonElement.Path[^1].IsArray);
            }
        }

        [Fact]
        public void Can_use_relational_model_with_functions_and_json_owned_types()
        {
            var modelBuilder = CreateConventionModelBuilder();

            modelBuilder.Entity<Order>(cb =>
            {
                cb.Ignore(c => c.Customer);
                cb.Ignore(c => c.Details);
                cb.Ignore(c => c.ComplexProperty);

                cb.OwnsOne(c => c.DateDetails, o => o.ToJson("date_details"));
                cb.OwnsMany(c => c.Addresses, o => o.ToJson("addresses"));
            });

            modelBuilder.HasDbFunction(
                typeof(RelationalModelTest).GetMethod(
                    nameof(GetOrdersForCustomer), BindingFlags.NonPublic | BindingFlags.Static, [typeof(int)])!);

            var model = Finalize(modelBuilder);

            var orderType = model.Model.FindEntityType(typeof(Order))!;

            var functionMappings = orderType.GetFunctionMappings().ToList();
            Assert.Single(functionMappings);

            var storeFunction = functionMappings[0].StoreFunction;
            Assert.Equal(
                [
                    nameof(Order.AlternateId), nameof(Order.CustomerId), nameof(Order.Id), nameof(Order.OrderDate), "addresses",
                    "date_details"
                ],
                storeFunction.Columns.Select(m => m.Name));
            Assert.NotNull(storeFunction.FindColumn("date_details"));
            Assert.NotNull(storeFunction.FindColumn("addresses"));
        }

        [Fact]
        public void Alternate_key_on_complex_property_is_mapped_to_unique_constraint()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Ignore<OrderDetails>();
            modelBuilder.Ignore<DateDetails>();
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Address>();
            modelBuilder.Entity<Order>(b => b.HasAlternateKey("ComplexProperty.Value"));

            var model = Finalize(modelBuilder);
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var table = orderType.GetTableMappings().Single().Table;
            var expectedColumnName = nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Value);

            var alternateKey = orderType.GetKeys().Single(k => !k.IsPrimaryKey());
            var uniqueConstraints = (SortedSet<UniqueConstraint>)alternateKey
                .FindRuntimeAnnotationValue(RelationalAnnotationNames.UniqueConstraintMappings)!;
            var uniqueConstraint = Assert.Single(uniqueConstraints);
            var column = Assert.Single(uniqueConstraint.Columns);
            Assert.Equal(expectedColumnName, column.Name);
            Assert.Same(table, column.Table);
        }

        [Fact]
        public void Index_on_complex_property_is_mapped_to_table_index()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Ignore<OrderDetails>();
            modelBuilder.Ignore<DateDetails>();
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Address>();
            modelBuilder.Entity<Order>(b => b.HasIndex("ComplexProperty.Number").IsUnique());

            var model = Finalize(modelBuilder);
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var table = orderType.GetTableMappings().Single().Table;
            var expectedColumnName = nameof(Order.ComplexProperty) + "_" + nameof(ComplexData.Number);

            var index = orderType.GetIndexes().Single();
            var tableIndexes = (SortedSet<TableIndex>)index
                .FindRuntimeAnnotationValue(RelationalAnnotationNames.TableIndexMappings)!;
            var tableIndex = Assert.Single(tableIndexes);
            Assert.True(tableIndex.IsUnique);
            var column = Assert.Single(tableIndex.Columns);
            Assert.Equal(expectedColumnName, column.Name);
            Assert.Same(table, column.Table);
        }

        [Fact]
        public void GetIndex_resolves_index_on_json_mapped_complex_property()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Ignore<OrderDetails>();
            modelBuilder.Ignore<DateDetails>();
            modelBuilder.Ignore<Customer>();
            modelBuilder.Ignore<Address>();
            modelBuilder.Entity<Order>(b =>
            {
                b.ComplexProperty(e => e.ComplexProperty, cb => cb.ToJson());
                b.HasIndex(e => e.ComplexProperty);
            });

            var model = Finalize(modelBuilder);
            var orderType = model.Model.FindEntityType(typeof(Order))!;
            var index = orderType.GetIndexes().Single();
            var complexProperty = orderType.FindComplexProperty(nameof(Order.ComplexProperty))!;

            Assert.Same(complexProperty, Assert.Single(index.Properties));

            var table = orderType.GetTableMappings().Single().Table;
            var jsonColumn = table.FindColumn(complexProperty)!;
            var tableIndexes = (SortedSet<TableIndex>)index
                .FindRuntimeAnnotationValue(RelationalAnnotationNames.TableIndexMappings)!;
            var tableIndex = Assert.Single(tableIndexes);
            Assert.Same(index, tableIndex.MappedIndexes.Single());
            var jsonIndex = Assert.IsType<RelationalJsonIndex>(tableIndex[RelationalAnnotationNames.JsonIndex]);
            var element = Assert.Single(jsonIndex.Elements);
            Assert.Same(jsonColumn, element.ContainingColumn);
            Assert.Null(element.PropertyName);
            Assert.Empty(element.Path);
            Assert.Null(jsonIndex.CollectionIndices);

            // Simulates the lookup performed by compiled-model code generation, which uses property paths.
#pragma warning disable EF1001 // Internal EF Core API usage.
            var resolved = RelationalModel.GetIndex(
                model.Model, orderType.Name, [nameof(Order.ComplexProperty)]);
#pragma warning restore EF1001 // Internal EF Core API usage.
            Assert.Same(index, resolved);
        }

        [Fact]
        public void Json_index_paths_traverse_nested_complex_properties()
        {
            var modelBuilder = CreateConventionModelBuilder();
            modelBuilder.Entity<EntityWithNestedComplexProperty>(b =>
            {
                b.ComplexProperty(
                    e => e.ComplexProperty, cb =>
                    {
                        cb.ToJson();
                        cb.ComplexProperty(
                            c => c.Nested, nb =>
                            {
                                nb.HasJsonPropertyName("nested_json");
                                nb.Property(n => n.Number).HasJsonPropertyName("number_json");
                            });
                    });
                b.HasIndex("ComplexProperty.Nested.Number");
                b.HasIndex("ComplexProperty.Nested");
            });

            var model = Finalize(modelBuilder);
            var entityType = model.Model.FindEntityType(typeof(EntityWithNestedComplexProperty))!;
            var table = entityType.GetTableMappings().Single().Table;
            var complexProperty = entityType.FindComplexProperty(nameof(EntityWithNestedComplexProperty.ComplexProperty))!;
            var jsonColumn = table.FindColumn(complexProperty)!;

            var scalarIndex = entityType.GetIndexes().Single(i => i.Properties is [IProperty]);
            var scalarTableIndexes = (SortedSet<TableIndex>)scalarIndex
                .FindRuntimeAnnotationValue(RelationalAnnotationNames.TableIndexMappings)!;
            var scalarTableIndex = Assert.Single(scalarTableIndexes);
            var scalarJsonIndex = Assert.IsType<RelationalJsonIndex>(scalarTableIndex[RelationalAnnotationNames.JsonIndex]);
            var scalarElement = Assert.Single(scalarJsonIndex.Elements);
            Assert.Same(jsonColumn, scalarElement.ContainingColumn);
            Assert.Equal("number_json", scalarElement.PropertyName);
            Assert.Equal(
                ["nested_json", "number_json"],
                scalarElement.Path.Select(s => s.PropertyName));
            Assert.All(scalarElement.Path, s => Assert.False(s.IsArray));
            Assert.Null(scalarJsonIndex.CollectionIndices);

            var nestedComplexIndex = entityType.GetIndexes().Single(i => i.Properties is [IComplexProperty]);
            var nestedTableIndexes = (SortedSet<TableIndex>)nestedComplexIndex
                .FindRuntimeAnnotationValue(RelationalAnnotationNames.TableIndexMappings)!;
            var nestedTableIndex = Assert.Single(nestedTableIndexes);
            var nestedJsonIndex = Assert.IsType<RelationalJsonIndex>(nestedTableIndex[RelationalAnnotationNames.JsonIndex]);
            var nestedElement = Assert.Single(nestedJsonIndex.Elements);
            Assert.Same(jsonColumn, nestedElement.ContainingColumn);
            Assert.Equal("nested_json", nestedElement.PropertyName);
            Assert.Equal(
                ["nested_json"],
                nestedElement.Path.Select(s => s.PropertyName));
            Assert.Null(nestedJsonIndex.CollectionIndices);
        }

        private static IRelationalModel Finalize(TestHelpers.TestModelBuilder modelBuilder)
            => modelBuilder.FinalizeModel(designTime: true).GetRelationalModel();

        protected virtual TestHelpers.TestModelBuilder CreateConventionModelBuilder()
            => FakeRelationalTestHelpers.Instance.CreateConventionBuilder(
                configureContext: b =>
                    b.ConfigureWarnings(w => w.Default(WarningBehavior.Throw)
                        .Ignore(RelationalEventId.ForeignKeyTpcPrincipalWarning)
                        .Ignore(RelationalEventId.AllIndexPropertiesNotMappedToAnyTable)
                        .Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning)));

        public static void AssertEqual(IRelationalModel expectedModel, IRelationalModel actualModel)
            => RelationalModelAsserter.Instance.AssertEqual(expectedModel, actualModel);

        private class ConcurrentlyInitializedModel() : RuntimeModel(skipDetectChanges: false, modelId: Guid.Empty, entityTypeCount: 0)
        {
            private bool _concurrentCallMade;

            public override Annotation? FindRuntimeAnnotation(string name)
            {
                var annotation = base.FindRuntimeAnnotation(name);
                if (name == RelationalAnnotationNames.RelationalModel
                    && annotation == null
                    && !_concurrentCallMade)
                {
                    // Simulates another thread creating the relational model right after this lookup didn't find it
                    _concurrentCallMade = true;
                    this.GetRelationalModel();
                }

                return annotation;
            }
        }

        public enum Mapping
        {
            TPH,
            TPT,
            TPC
        }

        private enum MyEnum : ulong
        {
            Sun,
            Mon,
            Tue
        }

        private abstract class AbstractBase
        {
            public int Id { get; set; }
            public Tag Tag { get; set; } = null!;
        }

        public class Tag
        {
            public string Name { get; set; } = null!;
        }

        private class Customer : AbstractBase
        {
            public string Name { get; set; } = null!;
            public short SomeShort { get; set; }
            public MyEnum EnumValue { get; set; }

            public IEnumerable<Order> Orders { get; set; } = null!;
        }

        private abstract class AbstractCustomer : Customer
        {
            public string AbstractString { get; set; } = null!;
        }

        private class SpecialCustomer : AbstractCustomer
        {
            public string Specialty { get; set; } = null!;
            public string RelatedCustomerSpecialty { get; set; } = null!;
            public SpecialCustomer RelatedCustomer { get; set; } = null!;
            public CustomerDetails Details { get; set; } = null!;
        }

        private class CustomerDetails
        {
            public string Address { get; set; } = null!;

            // ReSharper disable once UnusedAutoPropertyAccessor.Local
            public DateTime BirthDay { get; set; }
        }

        private class ExtraSpecialCustomer : SpecialCustomer;

        private class Order
        {
            public int Id { get; set; }
            public Guid AlternateId { get; set; }

            public DateTime OrderDate { get; set; }
            public DateDetails? DateDetails { get; set; }

            public int CustomerId { get; set; }
            public Customer Customer { get; set; } = null!;

            public OrderDetails? Details { get; set; }

            public ComplexData? ComplexProperty { get; set; }

            public List<Address> Addresses { get; set; } = null!;
        }

        private class OrderDetails
        {
            public int OrderId { get; set; }
            public Order Order { get; set; } = null!;
            public Guid AlternateId { get; set; }
            public bool Active { get; set; }

            public DateTime OrderDate { get; set; }
            public DateDetails DateDetails { get; set; } = null!;

            public Address BillingAddress { get; set; } = null!;
            public Address ShippingAddress { get; set; } = null!;
        }

        private class DateDetails
        {
            public DateTime Date { get; set; }
        }

        private class Address
        {
            public string Street { get; set; } = null!;
            public string City { get; set; } = null!;
        }

        private class EntityWithComplexProperty
        {
            public int Id { get; set; }
            public ComplexData? ComplexProperty { get; set; }
        }

        private class EntityWithComplexCollection
        {
            public int Id { get; set; }
            public List<ComplexData> ComplexCollection { get; set; } = null!;
        }

        private class EntityWithNestedComplexProperty
        {
            public int Id { get; set; }
            public OuterComplexData ComplexProperty { get; set; } = null!;
        }

        private abstract class TphBaseEntity
        {
            public int Id { get; set; }
        }

        private class EntityWithoutComplexProperty : TphBaseEntity;

        private class TphEntityWithComplexProperty : TphBaseEntity
        {
            public ComplexData ComplexProperty { get; set; } = null!;
        }

        private abstract class TptBaseEntityWithComplexProperty
        {
            public int Id { get; set; }
            public ComplexData ComplexProperty { get; set; } = null!;
        }

        private class TptDerivedEntityWithoutComplexProperty : TptBaseEntityWithComplexProperty;

        private class TpcBaseEntityWithComplexProperty
        {
            public int Id { get; set; }
            public ComplexData ComplexProperty { get; set; } = null!;
        }

        private class TpcDerivedEntityWithoutComplexProperty : TpcBaseEntityWithComplexProperty;

        private abstract class TptBaseWithComplexTypePK
        {
            public TptComplexKey Key { get; set; } = null!;
        }

        private class TptComplexKey
        {
            public int Id { get; set; }
        }

        private class TptDerivedWithComplexTypePK : TptBaseWithComplexTypePK
        {
            public int Extra { get; set; }
        }

        private class EntityWithJsonOwnedWithCollection
        {
            public int Id { get; set; }
            public JsonOwnedWithTags OwnedWithTags { get; set; } = null!;
        }

        private enum PrimitiveCollectionEnum
        {
            One,
            Two
        }

        private class JsonOwnedWithTags
        {
            public string Label { get; set; } = null!;
            public List<string> Tags { get; set; } = null!;
            public List<PrimitiveCollectionEnum> EnumValues { get; set; } = null!;
        }

        [ComplexType]
        private class ComplexData
        {
            public string? Value { get; set; }
            public int Number { get; set; }
        }

        [ComplexType]
        private class OuterComplexData
        {
            public string Value { get; set; } = null!;
            public NestedComplexData Nested { get; set; } = null!;
        }

        [ComplexType]
        private class NestedComplexData
        {
            public int Number { get; set; }
        }
    }
}

namespace NameSpace1
{
    public class SameEntityType
    {
        public int? MyValue { get; set; }
    }
}

namespace NameSpace2
{
    public class SameEntityType
    {
        public int MyValue { get; set; }
    }
}
