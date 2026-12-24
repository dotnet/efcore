// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore;

public class RelationalMetadataExtensionsTest
{
    [Fact]
    public void Can_get_and_set_fixed_length()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.Name)
            .Metadata;

        Assert.Null(property.IsFixedLength());

        property.SetIsFixedLength(true);

        Assert.True(property.IsFixedLength());

        property.SetIsFixedLength(false);

        Assert.False(property.IsFixedLength());

        property.SetIsFixedLength(null);

        Assert.Null(property.IsFixedLength());
    }

#pragma warning disable EF1001 // Internal EF Core API usage.
    [Fact]
    public void Converter_that_converts_nulls_decides_whether_column_is_nullable()
    {
        var modelBuilder = new ModelBuilder();
        var entityTypeBuilder = modelBuilder.Entity<Customer>();
        entityTypeBuilder.HasKey(e => e.Id);
        entityTypeBuilder.HasAlternateKey(e => e.AlternateId);
        var table = StoreObjectIdentifier.Table("Customer");

        var nullable = entityTypeBuilder.Property(e => e.EnumValue);
        AssertNullable(true, nullable.Metadata);

        nullable.HasConversion(new ValueConverter<MyEnum?, int>(v => v == null ? -1 : (int)v, v => v == -1 ? null : (MyEnum)v));
        AssertNullable(true, nullable.Metadata);

        nullable.HasConversion(
            new ValueConverter<MyEnum?, int>(v => v == null ? -1 : (int)v, v => v == -1 ? null : (MyEnum)v, convertsNulls: true));
        AssertNullable(false, nullable.Metadata);

        var required = entityTypeBuilder.Property(e => e.Name).IsRequired();
        AssertNullable(false, required.Metadata);

        required.HasConversion(new ValueConverter<string, string?>(v => v == "" ? null : v, v => v ?? "", convertsNulls: true));
        AssertNullable(true, required.Metadata);

        // A key is never nullable.
        var key = entityTypeBuilder.Property(e => e.Id);
        key.HasConversion(new ValueConverter<int, int?>(v => v == 0 ? null : v, v => v ?? 0, convertsNulls: true));
        AssertNullable(false, key.Metadata);

        var alternateKey = entityTypeBuilder.Property(e => e.AlternateId);
        alternateKey.HasConversion(
            new ValueConverter<Guid, Guid?>(v => v == Guid.Empty ? null : v, v => v ?? Guid.Empty, convertsNulls: true));
        AssertNullable(false, alternateKey.Metadata);

        void AssertNullable(bool expected, IReadOnlyProperty property)
        {
            Assert.Equal(expected, property.IsColumnNullable());
            Assert.Equal(expected, property.IsColumnNullable(table));
        }
    }
#pragma warning restore EF1001

    [Fact]
    public void Can_get_and_set_index_filter()
    {
        var modelBuilder = new ModelBuilder();

        var index = modelBuilder
            .Entity<Customer>()
            .HasIndex(e => e.Id)
            .HasFilter("[Id] % 2 = 0")
            .Metadata;

        Assert.Equal("[Id] % 2 = 0", index.GetFilter());

        index.SetFilter("[Id] % 3 = 0");

        Assert.Equal("[Id] % 3 = 0", index.GetFilter());
    }

    [Fact]
    public void Can_get_and_set_column_name()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.Name)
            .Metadata;

        Assert.Equal("Name", property.GetColumnName());

        property.SetColumnName("Eman");

        Assert.Equal("Name", property.Name);
        Assert.Equal("Eman", property.GetColumnName());

        property.SetColumnName(null);

        Assert.Equal("Name", property.GetColumnName());
    }

    [Fact]
    public void Can_get_and_set_table_name()
    {
        var modelBuilder = new ModelBuilder();

        var entityType = modelBuilder
            .Entity<Customer>()
            .Metadata;

        Assert.Equal("Customer", entityType.GetTableName());

        entityType.SetTableName("Customizer");

        Assert.Equal("Customer", entityType.DisplayName());
        Assert.Equal("Customizer", entityType.GetTableName());

        entityType.SetTableName(null);

        Assert.Null(entityType.GetTableName());
    }

    [Fact]
    public void Can_get_and_set_schema_name_on_entity_type()
    {
        var modelBuilder = new ModelBuilder();

        var entityType = modelBuilder
            .Entity<Customer>()
            .Metadata;

        Assert.Null(entityType.GetSchema());

        entityType.SetSchema("db0");

        Assert.Equal("db0", entityType.GetSchema());

        entityType.SetSchema(null);

        Assert.Null(entityType.GetSchema());
    }

    [Fact]
    public void Gets_model_schema_if_schema_on_entity_type_not_set()
    {
        var modelBuilder = new ModelBuilder();

        var entityType = modelBuilder
            .Entity<Customer>()
            .Metadata;

        Assert.Null(entityType.GetSchema());

        modelBuilder.Model.SetDefaultSchema("db0");

        Assert.Equal("db0", entityType.GetSchema());

        modelBuilder.Model.SetDefaultSchema(null);

        Assert.Null(entityType.GetSchema());
    }

    [Fact]
    public void Can_get_and_set_view_schema_name_on_entity_type()
    {
        var modelBuilder = new ModelBuilder();

        var entityType = modelBuilder
            .Entity<Customer>()
            .Metadata;

        Assert.Null(entityType.GetViewSchema());

        modelBuilder.HasDefaultSchema("dbo");

        Assert.Null(entityType.GetViewSchema());

        entityType.SetViewName("CustomerView");

        Assert.Equal("dbo", entityType.GetViewSchema());

        entityType.SetViewSchema(null);

        Assert.Equal("dbo", entityType.GetViewSchema());

        entityType.SetViewSchema("db0");

        Assert.Equal("db0", entityType.GetViewSchema());

        entityType.SetViewName(null);

        Assert.Equal("db0", entityType.GetViewSchema());

        entityType.SetViewSchema(null);

        Assert.Equal("dbo", entityType.GetViewSchema());

        modelBuilder.HasDefaultSchema(null);

        Assert.Null(entityType.GetViewSchema());
    }

    [Fact]
    public void Can_get_and_set_column_type()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.Name)
            .Metadata;

        Assert.Null(property.GetColumnType());

        property.SetColumnType("nvarchar(max)");

        Assert.Equal("nvarchar(max)", property.GetColumnType());

        property.SetColumnType(null);

        Assert.Null(property.GetColumnType());
    }

    [Fact]
    public void Can_get_and_set_column_default_expression()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.Name)
            .Metadata;

        Assert.Null(property.GetDefaultValueSql());

        property.SetDefaultValueSql("newsequentialid()");

        Assert.Equal("newsequentialid()", property.GetDefaultValueSql());

        property.SetDefaultValueSql(null);

        Assert.Null(property.GetDefaultValueSql());
    }

    [Fact]
    public void Can_get_and_set_column_computed_expression()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.Name)
            .Metadata;

        Assert.Null(property.GetComputedColumnSql());

        property.SetComputedColumnSql("newsequentialid()");

        Assert.Equal("newsequentialid()", property.GetComputedColumnSql());

        property.SetComputedColumnSql(null);

        Assert.Null(property.GetComputedColumnSql());
    }

    [Fact]
    public void Can_get_and_set_column_default_value()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.AlternateId)
            .Metadata;

        Assert.Equal(Guid.Empty, property.GetDefaultValue());

        var guid = new Guid("{3FDFC4F5-AEAB-4D72-9C96-201E004349FA}");

        property.SetDefaultValue(guid);

        Assert.Equal(guid, property.GetDefaultValue());

        property.SetDefaultValue(null);

        Assert.Equal(Guid.Empty, property.GetDefaultValue());
    }

    [Fact]
    public void Can_get_and_set_column_default_value_of_enum_type()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.EnumValue)
            .Metadata;

        Assert.Null(property.GetDefaultValue());

        property.SetDefaultValue(MyEnum.Mon);

        Assert.Equal(typeof(MyEnum), property.GetDefaultValue()!.GetType());
        Assert.Equal(MyEnum.Mon, property.GetDefaultValue());

        property.SetDefaultValue(null);

        Assert.Null(property.GetDefaultValue());
    }

    [Fact]
    public void Throws_when_setting_column_default_value_of_wrong_type()
    {
        var modelBuilder = new ModelBuilder();

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.Name)
            .Metadata;

        Assert.Null(property.GetDefaultValue());

        var guid = new Guid("{3FDFC4F5-AEAB-4D72-9C96-201E004349FA}");

        Assert.Equal(
            RelationalStrings.IncorrectDefaultValueType(
                guid, typeof(Guid).Name, property.Name, property.ClrType, property.DeclaringType.DisplayName()),
            Assert.Throws<InvalidOperationException>(() => property.SetDefaultValue(guid)).Message);
    }

    [Fact]
    public void Can_get_and_set_column_key_name()
    {
        var modelBuilder = new ModelBuilder();

        var key = modelBuilder
            .Entity<Customer>()
            .HasKey(e => e.Id)
            .Metadata;

        Assert.Equal("PK_Customer", key.GetName());

        key.SetName("PrimaryKey");

        Assert.Equal("PrimaryKey", key.GetName());

        key.SetName(null);

        Assert.Equal("PK_Customer", key.GetName());
    }

    [Fact]
    public void Can_get_and_set_column_foreign_key_name()
    {
        var modelBuilder = new ModelBuilder();

        modelBuilder
            .Entity<Customer>()
            .HasKey(e => e.Id);

        var foreignKey = modelBuilder
            .Entity<Order>()
            .HasOne<Customer>()
            .WithOne()
            .HasForeignKey<Order>(e => e.CustomerId)
            .Metadata;

        Assert.Equal("FK_Order_Customer_CustomerId", foreignKey.GetConstraintName());

        foreignKey.SetConstraintName("FK");

        Assert.Equal("FK", foreignKey.GetConstraintName());

        foreignKey.SetConstraintName(null);

        Assert.Equal("FK_Order_Customer_CustomerId", foreignKey.GetConstraintName());
    }

    [Fact]
    public void Can_get_and_set_foreign_key_excluded_from_migrations()
    {
        var modelBuilder = new ModelBuilder();

        modelBuilder
            .Entity<Customer>()
            .HasKey(e => e.Id);

        var foreignKey = modelBuilder
            .Entity<Order>()
            .HasOne<Customer>()
            .WithOne()
            .HasForeignKey<Order>(e => e.CustomerId)
            .Metadata;

        Assert.False(foreignKey.IsExcludedFromMigrations());

        foreignKey.SetIsExcludedFromMigrations(true);

        Assert.True(foreignKey.IsExcludedFromMigrations());

        foreignKey.SetIsExcludedFromMigrations(false);

        Assert.False(foreignKey.IsExcludedFromMigrations());

        foreignKey.SetIsExcludedFromMigrations(null);

        Assert.False(foreignKey.IsExcludedFromMigrations());
    }

    [Fact]
    public void Can_get_and_set_index_name()
    {
        var modelBuilder = new ModelBuilder();

        var index = modelBuilder
            .Entity<Customer>()
            .HasIndex(e => e.Id)
            .Metadata;

        Assert.Equal("IX_Customer_Id", index.GetDatabaseName());

        index.SetDatabaseName("MyIndex");

        Assert.Equal("MyIndex", index.GetDatabaseName());

        index.SetDatabaseName(null);

        Assert.Equal("IX_Customer_Id", index.GetDatabaseName());
    }

    [Fact]
    public void Can_get_and_set_discriminator()
    {
        var modelBuilder = new ModelBuilder();

        var entityType = modelBuilder
            .Entity<Customer>()
            .Metadata;

        Assert.Null(entityType.FindDiscriminatorProperty());

        var property = entityType.AddProperty("D", typeof(string));

        entityType.SetDiscriminatorProperty(property);

        Assert.Same(property, entityType.FindDiscriminatorProperty());

        entityType.SetDiscriminatorProperty(null);

        Assert.Null(entityType.FindDiscriminatorProperty());
    }

    [Fact]
    public void Can_get_and_set_schema_name_on_model()
    {
        var modelBuilder = new ModelBuilder();
        var model = modelBuilder.Model;

        Assert.Null(model.GetDefaultSchema());

        model.SetDefaultSchema("db0");

        Assert.Equal("db0", model.GetDefaultSchema());

        model.SetDefaultSchema(null);

        Assert.Null(model.GetDefaultSchema());
    }

    [Fact]
    public void Can_get_and_set_dbfunction()
    {
        var testMethod = typeof(RelationalMetadataExtensionsTest).GetTypeInfo().GetDeclaredMethod(nameof(MethodA))!;

        var modelBuilder = new ModelBuilder();
        var model = modelBuilder.Model;

        Assert.Null(model.FindDbFunction(testMethod));

        var dbFunc = model.AddDbFunction(testMethod);

        Assert.NotNull(dbFunc);
        Assert.NotNull(dbFunc.Name);
        Assert.Null(dbFunc.Schema);
        Assert.True(((IConventionDbFunction)dbFunc).IsInModel);

        Assert.Same(dbFunc, model.RemoveDbFunction(testMethod));

        Assert.False(((IConventionDbFunction)dbFunc).IsInModel);
    }

    public static int MethodA(string a, int b)
        => throw new NotImplementedException();

    [Fact]
    public void Can_get_and_set_sequence()
    {
        var modelBuilder = new ModelBuilder();
        var model = modelBuilder.Model;

        Assert.Null(model.FindSequence("Foo"));

        var sequence = model.AddSequence("Foo");

        Assert.Equal("Foo", model.FindSequence("Foo")!.Name);

        Assert.Equal("Foo", sequence.Name);
        Assert.Null(sequence.Schema);
        Assert.Equal(1, sequence.IncrementBy);
        Assert.Equal(1, sequence.StartValue);
        Assert.Null(sequence.MinValue);
        Assert.Null(sequence.MaxValue);
        Assert.Same(typeof(long), sequence.Type);
        Assert.False(sequence.IsCyclic);
        Assert.True(((IConventionSequence)sequence).IsInModel);

        Assert.Same(sequence, model.FindSequence("Foo"));

        sequence.StartValue = 1729;
        sequence.IncrementBy = 11;
        sequence.MinValue = 2001;
        sequence.MaxValue = 2010;
        sequence.Type = typeof(int);

        Assert.Equal("Foo", sequence.Name);
        Assert.Null(sequence.Schema);
        Assert.Equal(11, sequence.IncrementBy);
        Assert.Equal(1729, sequence.StartValue);
        Assert.Equal(2001, sequence.MinValue);
        Assert.Equal(2010, sequence.MaxValue);
        Assert.Same(typeof(int), sequence.Type);

        Assert.Same(sequence, model.RemoveSequence("Foo"));

        Assert.False(((IConventionSequence)sequence).IsInModel);
    }

    [Fact]
    public void Can_get_and_set_sequence_with_schema_name()
    {
        var modelBuilder = new ModelBuilder();
        var model = modelBuilder.Model;

        Assert.Null(model.FindSequence("Foo", "Smoo"));

        var sequence = model.AddSequence("Foo", "Smoo");

        Assert.Equal("Foo", model.FindSequence("Foo", "Smoo")!.Name);
        Assert.Equal("Foo", model.FindSequence("Foo", "Smoo")!.Name);

        Assert.Equal("Foo", sequence.Name);
        Assert.Equal("Smoo", sequence.Schema);
        Assert.Equal(1, sequence.IncrementBy);
        Assert.Equal(1, sequence.StartValue);
        Assert.Null(sequence.MinValue);
        Assert.Null(sequence.MaxValue);
        Assert.Same(typeof(long), sequence.Type);

        Assert.Same(sequence, model.FindSequence("Foo", "Smoo"));

        sequence.StartValue = 1729;
        sequence.IncrementBy = 11;
        sequence.MinValue = 2001;
        sequence.MaxValue = 2010;
        sequence.Type = typeof(int);

        Assert.Equal("Foo", sequence.Name);
        Assert.Equal("Smoo", sequence.Schema);
        Assert.Equal(11, sequence.IncrementBy);
        Assert.Equal(1729, sequence.StartValue);
        Assert.Equal(2001, sequence.MinValue);
        Assert.Equal(2010, sequence.MaxValue);
        Assert.Same(typeof(int), sequence.Type);
    }

    [Fact]
    public void Sequence_is_in_model_schema_if_schema_not_specified()
    {
        var modelBuilder = new ModelBuilder();
        var model = modelBuilder.Model;
        model.SetDefaultSchema("Smoo");

        Assert.Null(model.FindSequence("Foo"));

        var sequence = model.AddSequence("Foo");

        Assert.Same(sequence, model.FindSequence("Foo"));

        Assert.Equal("Foo", sequence.Name);
        Assert.Equal("Smoo", sequence.Schema);
        Assert.Equal(1, sequence.IncrementBy);
        Assert.Equal(1, sequence.StartValue);
        Assert.Null(sequence.MinValue);
        Assert.Null(sequence.MaxValue);
        Assert.Same(typeof(long), sequence.Type);
    }

    [Fact]
    public void Returns_same_sequence_if_schema_not_specified_explicitly()
    {
        var modelBuilder = new ModelBuilder();
        var model = modelBuilder.Model;

        Assert.Null(model.FindSequence("Foo"));

        var sequence = model.AddSequence("Foo");

        Assert.Same(sequence, model.FindSequence("Foo"));

        Assert.Equal("Foo", sequence.Name);
        Assert.Null(sequence.Schema);
        Assert.Equal(1, sequence.IncrementBy);
        Assert.Equal(1, sequence.StartValue);
        Assert.Null(sequence.MinValue);
        Assert.Null(sequence.MaxValue);
        Assert.Same(typeof(long), sequence.Type);

        model.SetDefaultSchema("Smoo");

        Assert.Same(sequence, model.FindSequence("Foo"));

        sequence.StartValue = 1729;
        sequence.IncrementBy = 11;
        sequence.MinValue = 2001;
        sequence.MaxValue = 2010;
        sequence.Type = typeof(int);

        Assert.Equal("Foo", sequence.Name);
        Assert.Equal("Smoo", sequence.Schema);
        Assert.Equal(11, sequence.IncrementBy);
        Assert.Equal(1729, sequence.StartValue);
        Assert.Equal(2001, sequence.MinValue);
        Assert.Equal(2010, sequence.MaxValue);
        Assert.Same(typeof(int), sequence.Type);
    }

    [Fact]
    public void Can_get_multiple_sequences()
    {
        var modelBuilder = new ModelBuilder();
        var model = modelBuilder.Model;

        model.AddSequence("Fibonacci");
        model.AddSequence("Golomb");

        var sequences = model.GetSequences();

        Assert.Equal(2, sequences.Count());
        Assert.Contains(sequences, s => s.Name == "Fibonacci");
        Assert.Contains(sequences, s => s.Name == "Golomb");
    }

    [Fact]
    public void AddCheckConstraint_with_duplicate_names_throws_exception()
    {
        var entityTypeBuilder = CreateConventionModelBuilder().Entity<Customer>();
        var entityType = entityTypeBuilder.Metadata;

        entityType.AddCheckConstraint("CK_Customer_AlternateId", "AlternateId > Id");

        Assert.Equal(
            RelationalStrings.DuplicateCheckConstraint("CK_Customer_AlternateId", entityType.DisplayName(), entityType.DisplayName()),
            Assert.Throws<InvalidOperationException>(() => entityType.AddCheckConstraint("CK_Customer_AlternateId", "AlternateId < Id"))
                .Message);
    }

    [Fact]
    public void RemoveCheckConstraint_returns_constraint_when_constraint_exists()
    {
        var entityTypeBuilder = CreateConventionModelBuilder().Entity<Customer>();
        var entityType = entityTypeBuilder.Metadata;

        var constraint = entityType.AddCheckConstraint("CK_Customer_AlternateId", "AlternateId > Id");

        Assert.Same(constraint, entityType.RemoveCheckConstraint("CK_Customer_AlternateId"));
    }

    [Fact]
    public void RemoveCheckConstraint_returns_null_when_constraint_is_missing()
    {
        var entityTypeBuilder = CreateConventionModelBuilder().Entity<Customer>();
        var entityType = entityTypeBuilder.Metadata;

        Assert.Null(entityType.RemoveCheckConstraint("CK_Customer_AlternateId"));
    }

    protected virtual ModelBuilder CreateConventionModelBuilder()
        => FakeRelationalTestHelpers.Instance.CreateConventionBuilder();

    private enum MyEnum : byte
    {
        Son,
        Mon,
        Tue
    }

    private class Customer
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public Guid AlternateId { get; set; }
        public MyEnum? EnumValue { get; set; }
    }

    private class SpecialCustomer : Customer;

    private class Order
    {
        public int OrderId { get; set; }
        public int CustomerId { get; set; }
        public Customer Customer { get; set; } = null!;
    }
}
