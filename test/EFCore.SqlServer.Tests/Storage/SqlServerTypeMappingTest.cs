// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using System.Linq.Expressions;
using Microsoft.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore.Design.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Internal;
using Microsoft.EntityFrameworkCore.TestUtilities.Xunit;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Storage;

public class SqlServerTypeMappingTest : RelationalTypeMappingTest
{
    [Theory, InlineData(false), InlineData(true)]
    public void Model_aware_lookup_preserves_explicit_string_facets(bool json)
    {
        var model = SqlServerTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
                c.DefaultTypeMapping<string>().HasColumnType("nvarchar(128)").HasMaxLength(128).IsUnicode().IsFixedLength(false))
            .FinalizeModel();
        IRelationalTypeMappingSource source = GetTypeMappingSource();
        var requestedMapping = source.FindMapping(
            typeof(string), model, null, "char(32)", unicode: false, size: 32, fixedLength: true)!
            .WithTypeMappingInfo(new RelationalTypeMappingInfo(json: json));
        var mapping = source.FindMapping(requestedMapping, model)!;

        Assert.Equal(json, mapping.IsJson);
        Assert.Equal("char(32)", mapping.StoreType);
        Assert.Equal(32, mapping.Size);
        Assert.False(mapping.IsUnicode);
        Assert.True(mapping.IsFixedLength);
        Assert.Same(mapping, ((ITypeMappingSource)source).FindMapping((CoreTypeMapping)requestedMapping, model));

        var defaultMapping = source.FindMapping(typeof(string), model, elementMapping: null, storeTypeName: null)!;
        Assert.Equal("nvarchar(128)", defaultMapping.StoreType);
        Assert.Equal(128, defaultMapping.Size);
        Assert.True(defaultMapping.IsUnicode);
        Assert.False(defaultMapping.IsFixedLength);

        var legacyMapping = source.FindMapping(typeof(string), "char(32)", default)!;
        Assert.Equal("char(32)", legacyMapping.StoreType);
    }

    [Fact]
    public void Model_aware_lookup_preserves_explicit_precision_and_scale()
    {
        var model = SqlServerTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<decimal>().HasPrecision(18, 6)).FinalizeModel();
        var source = GetTypeMappingSource();
        var requestedMapping = source.FindMapping(typeof(decimal), model, elementMapping: null, storeTypeName: null, precision: 9, scale: 2)!;
        var mapping = source.FindMapping(requestedMapping, model)!;

        Assert.Equal("decimal(9,2)", mapping.StoreType);
        Assert.Equal(9, mapping.Precision);
        Assert.Equal(2, mapping.Scale);
    }

    [Theory]
    [InlineData(typeof(string), true, false, "nvarchar(450)", 450)]
    [InlineData(typeof(byte[]), false, true, "rowversion", 8)]
    public void Model_aware_lookup_preserves_key_and_rowversion_facets(
        Type type, bool keyOrIndex, bool rowVersion, string storeType, int size)
    {
        var model = SqlServerTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
        var mapping = GetTypeMappingSource().FindMapping(
            type, model, elementMapping: null, storeTypeName: null, keyOrIndex: keyOrIndex, rowVersion: rowVersion)!;

        Assert.Equal(storeType, mapping.StoreType);
        Assert.Equal(size, mapping.Size);
    }

    [Theory]
    [InlineData("nvarchar(max)", 0, 4000)]
    [InlineData("nvarchar(max)", 2, 4000)]
    [InlineData("nvarchar(max)", 4000, 4000)]
    [InlineData("nvarchar(max)", 4001, -1)]
    [InlineData("json", 0, 4000)]
    [InlineData("json", 2, 4000)]
    [InlineData("json", 4000, 4000)]
    [InlineData("json", 4001, -1)]
    [InlineData("JSON", 2, 4000)]
    [InlineData("NVARCHAR(max)", 2, 4000)]
    public void JSON_document_parameter_sizes_are_bucketed(string storeType, int length, int expectedSize)
    {
        var model = SqlServerTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
        var mapping = GetTypeMappingSource().FindMapping(typeof(string), model, null, storeType, json: true)!;
        var json = length == 0 ? null : "[" + new string(' ', length - 2) + "]";

        using var command = CreateTestCommand();
        var parameter = mapping.CreateParameter(command, "p", json);

        Assert.Equal((object?)json ?? DBNull.Value, parameter.Value);
        Assert.Equal(expectedSize, parameter.Size);
        Assert.Equal(
            storeType.Equals("json", StringComparison.OrdinalIgnoreCase) ? SqlDbType.Json : SqlDbType.NVarChar,
            Assert.IsType<SqlParameter>(parameter).SqlDbType);
    }

    [Theory]
    [InlineData("json", "CAST(N'{\"value\":1}' AS json)")]
    [InlineData("JSON", "CAST(N'{\"value\":1}' AS json)")]
    [InlineData("nvarchar(max)", "N'{\"value\":1}'")]
    [InlineData("NVARCHAR(max)", "N'{\"value\":1}'")]
    public void JSON_document_literal_preserves_store_type_case(string storeType, string expectedLiteral)
    {
        var model = SqlServerTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
        var mapping = GetTypeMappingSource().FindMapping(typeof(string), model, null, storeType, json: true)!;

        Assert.Equal(expectedLiteral, mapping.GenerateSqlLiteral("""{"value":1}"""));
    }

    [Fact]
    public void Native_JSON_primitive_collection_literal_preserves_unicode()
        => Assert.Equal(
            """CAST(N'["值"]' AS json)""",
            SqlServerJsonTypeMapping.Default.GenerateSqlLiteral("""["值"]"""));

    [Fact]
    public void Long_mapping_preserves_provider_value_comparer()
    {
        var comparer = new ValueComparer<long>((left, right) => left == right, value => value.GetHashCode());
        var providerComparer = new ValueComparer<long>((left, right) => left % 10 == right % 10, value => (value % 10).GetHashCode());

        var mapping = new SqlServerLongTypeMapping("bigint", comparer: comparer, providerValueComparer: providerComparer);

        Assert.Same(comparer, mapping.Comparer);
        Assert.Same(providerComparer, mapping.ProviderValueComparer);
        Assert.False(mapping.KeyComparer.Equals(1L, 11L));
        Assert.True(mapping.ProviderValueComparer.Equals(1L, 11L));
    }

    [Theory]
    [InlineData("nvarchar(max)", "{\"a\":\"\u503C'\"}", "N'{\"a\":\"\u503C''\"}'")]
    [InlineData("json", "{\"a\":\"\u503C'\"}", "CAST(N'{\"a\":\"\u503C''\"}' AS json)")]
    [InlineData("nvarchar(max)", "{\"a\":\"ascii\"}", "N'{\"a\":\"ascii\"}'")]
    [InlineData("json", "{\"a\":\"ascii\"}", "CAST(N'{\"a\":\"ascii\"}' AS json)")]
    public void Structural_json_literals_preserve_unicode(string storeType, string json, string expected)
        => Assert.Equal(expected, new SqlServerStructuralJsonTypeMapping(storeType).GenerateSqlLiteral(json));

    [Fact]
    public void Quoted_JSON_mapping_preserves_scalar_parameter_configuration()
    {
        var source = GetTypeMappingSource();
        var model = SqlServerTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
#pragma warning disable EF9100 // Precompiled query is experimental.
        var quote = (MethodCallExpression)RelationalExpressionQuotingUtilities.QuoteTypeMapping(
            source.FindMapping(typeof(string), model, null, source.GetMapping(typeof(string)).StoreType, json: true)!, model, source);
#pragma warning restore EF9100
        var relationalModel = (ParameterExpression)((MemberExpression)quote.Arguments[1]).Expression!;
        var mapping = Expression.Lambda<Func<RelationalTypeMappingSource, RelationalModel, RelationalTypeMapping>>(
            quote, (ParameterExpression)quote.Object!, relationalModel).Compile(preferInterpretation: true)(
            source, new RelationalModel(model));

        using var command = CreateTestCommand();
        var textParameter = mapping.CreateParameter(command, "p", "a");
        Assert.Equal("a", textParameter.Value);
        Assert.Equal(DbType.String, textParameter.DbType);
        Assert.Equal(4000, textParameter.Size);

        var numberParameter = mapping.CreateParameter(command, "p", 42);
        Assert.Equal(42, numberParameter.Value);
        Assert.Equal(DbType.Int32, numberParameter.DbType);

        var decimalParameter = mapping.CreateParameter(command, "p", 12345678901234567890.12345678m);
        Assert.Equal(12345678901234567890.12345678m, decimalParameter.Value);
        Assert.Equal(DbType.Decimal, decimalParameter.DbType);
        Assert.Equal(0, decimalParameter.Precision);
        Assert.Equal(0, decimalParameter.Scale);
    }

    [Theory, InlineData(nameof(ChangeTracker.DetectChanges), false), InlineData(nameof(PropertyEntry.CurrentValue), false),
     InlineData(nameof(PropertyEntry.OriginalValue), false), InlineData(nameof(ChangeTracker.DetectChanges), true),
     InlineData(nameof(PropertyEntry.CurrentValue), true), InlineData(nameof(PropertyEntry.OriginalValue), true)]
    public void Row_version_is_marked_as_modified_only_if_it_really_changed(string mode, bool changeValue)
    {
        using var context = new OptimisticContext();
        var token = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var newToken = changeValue ? [1, 2, 3, 4, 0, 6, 7, 8] : token;

        var entity = context.Attach(
            new WithRowVersion { Id = 789, Version = token.ToArray() }).Entity;

        var propertyEntry = context.Entry(entity).Property(e => e.Version);

        Assert.Equal(token, propertyEntry.CurrentValue);
        Assert.Equal(token, propertyEntry.OriginalValue);
        Assert.False(propertyEntry.IsModified);
        Assert.Equal(EntityState.Unchanged, context.Entry(entity).State);

        switch (mode)
        {
            case nameof(ChangeTracker.DetectChanges):
                entity.Version = newToken.ToArray();
                context.ChangeTracker.DetectChanges();
                break;
            case nameof(PropertyEntry.CurrentValue):
                propertyEntry.CurrentValue = newToken.ToArray();
                break;
            case nameof(PropertyEntry.OriginalValue):
                propertyEntry.OriginalValue = newToken.ToArray();
                break;
            default:
                throw new NotImplementedException("Unexpected test mode.");
        }

        Assert.Equal(changeValue, propertyEntry.IsModified);
        Assert.Equal(changeValue ? EntityState.Modified : EntityState.Unchanged, context.Entry(entity).State);
    }

    private class WithRowVersion
    {
        public int Id { get; set; }
        public byte[] Version { get; set; } = null!;
    }

    private class OptimisticContext : DbContext
    {
        public DbSet<WithRowVersion> _ { get; set; } = null!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInternalServiceProvider(SqlServerFixture.DefaultServiceProvider)
                .UseSqlServer("Data Source=Branston");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<WithRowVersion>().Property(e => e.Version).IsRowVersion();
    }

    protected override DbCommand CreateTestCommand()
        => new SqlCommand();

    [Theory, InlineData(typeof(SqlServerDateTimeOffsetTypeMapping), typeof(DateTimeOffset)),
     InlineData(typeof(SqlServerDoubleTypeMapping), typeof(double)), InlineData(typeof(SqlServerFloatTypeMapping), typeof(float)),
     InlineData(typeof(SqlServerTimeSpanTypeMapping), typeof(TimeSpan))]
    public override void Create_and_clone_with_converter(Type mappingType, Type type)
        => base.Create_and_clone_with_converter(mappingType, type);

    [Fact]
    public void Create_and_clone_SQL_Server_DateTime_mappings_with_converter()
    {
        var mapping = (RelationalTypeMapping)Activator.CreateInstance(
            typeof(SqlServerDateTimeTypeMapping),
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.CreateInstance,
            null,
            [FakeTypeMapping.CreateParameters(typeof(SqlServerDateTimeTypeMapping)), SqlDbType.SmallDateTime],
            null,
            null)!;

        var clone = AssertClone(typeof(SqlServerDateTimeTypeMapping), mapping);

        Assert.Equal(SqlDbType.SmallDateTime, ((SqlServerDateTimeTypeMapping)clone).SqlType);
    }

    [Fact]
    public virtual void Create_and_clone_SQL_Server_sized_mappings_with_converter()
        => ConversionCloneTest(
            typeof(SqlServerByteArrayTypeMapping),
            typeof(byte[]),
            SqlDbType.Image);

    [Fact]
    public virtual void Create_and_clone_SQL_Server_unicode_sized_mappings_with_converter()
        => UnicodeConversionCloneTest(
            typeof(SqlServerStringTypeMapping),
            typeof(string),
            SqlDbType.Text);

    [Fact]
    public virtual void Create_and_clone_UDT_mapping_with_converter()
    {
        Func<object, Expression> literalGenerator = Expression.Constant;

        var mapping = new SqlServerUdtTypeMapping(
            typeof(object),
            "storeType",
            literalGenerator,
            StoreTypePostfix.None,
            "udtType",
            CreateConverter(typeof(object)),
            CreateComparer(typeof(object)),
            CreateComparer(typeof(object)),
            DbType.VarNumeric,
            false,
            33,
            true);

        var clone = (SqlServerUdtTypeMapping)mapping.WithStoreTypeAndSize("<clone>", 66);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("storeType", mapping.StoreType);
        Assert.Equal("<clone>", clone.StoreType);
        Assert.Equal("udtType", mapping.UdtTypeName);
        Assert.Equal("udtType", clone.UdtTypeName);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Equal(33, mapping.Size);
        Assert.Equal(66, clone.Size);
        Assert.False(mapping.IsUnicode);
        Assert.False(clone.IsUnicode);
        Assert.NotNull(mapping.Converter);
        Assert.Same(mapping.Converter, clone.Converter);
        Assert.Same(mapping.Comparer, clone.Comparer);
        Assert.Same(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(typeof(object), clone.ClrType);
        Assert.True(mapping.IsFixedLength);
        Assert.True(clone.IsFixedLength);
        Assert.Same(literalGenerator, clone.LiteralGenerator);

        var newConverter = CreateConverter(typeof(object));
        clone = (SqlServerUdtTypeMapping)mapping.WithComposedConverter(newConverter);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("storeType", mapping.StoreType);
        Assert.Equal("storeType", clone.StoreType);
        Assert.Equal("udtType", mapping.UdtTypeName);
        Assert.Equal("udtType", clone.UdtTypeName);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Equal(33, mapping.Size);
        Assert.Equal(33, clone.Size);
        Assert.False(mapping.IsUnicode);
        Assert.False(clone.IsUnicode);
        Assert.NotSame(mapping.Converter, clone.Converter);
        Assert.Same(mapping.Comparer, clone.Comparer);
        Assert.Same(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(typeof(object), clone.ClrType);
        Assert.True(mapping.IsFixedLength);
        Assert.True(clone.IsFixedLength);
        Assert.Same(literalGenerator, clone.LiteralGenerator);
    }

    public static RelationalTypeMapping GetMapping(Type type)
        => new SqlServerTypeMappingSource(
                TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
                TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>(),
                TestServiceFactory.Instance.Create<SqlServerSingletonOptions>())
            .FindMapping(type)!;

    public override void ByteArray_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(GetMapping(typeof(byte[])), new byte[] { 0xDA, 0x7A }, "0xDA7A");

    public override void Byte_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(byte));

        Test_GenerateSqlLiteral_helper(typeMapping, byte.MinValue, "CAST(0 AS tinyint)");
        Test_GenerateSqlLiteral_helper(typeMapping, byte.MaxValue, "CAST(255 AS tinyint)");
    }

    public override void DateTimeOffset_literal_generated_correctly()
    {
        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(DateTimeOffset)),
            new DateTimeOffset(2015, 3, 12, 13, 36, 37, new TimeSpan(-7, 0, 0)).AddTicks(1234567),
            "'2015-03-12T13:36:37.1234567-07:00'");

        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(DateTimeOffset)),
            new DateTimeOffset(2015, 3, 12, 13, 36, 37, new TimeSpan(-7, 0, 0)).AddTicks(1230000),
            "'2015-03-12T13:36:37.1230000-07:00'"); //should this really output trailing zeros?
    }

    [Fact]
    public override void TimeOnly_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(TimeOnly));

        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15), "'13:10:15'");
        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15, 120), "'13:10:15.12'");
        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15, 120, 20), "'13:10:15.12002'");
    }

    [Fact]
    public override void DateOnly_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(DateOnly)),
            new DateOnly(2015, 3, 12),
            "'2015-03-12'");

    [Fact]
    public override void Timespan_literal_generated_correctly()
    {
        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(TimeSpan)),
            new TimeSpan(13, 10, 15),
            "'13:10:15'");

        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(TimeSpan)),
            new TimeSpan(0, 13, 10, 15, 120),
            "'13:10:15.12'");

        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(TimeSpan)),
            new TimeSpan(0, 13, 10, 15, 120, 20),
            "'13:10:15.12002'");

        // Fractional seconds below a millisecond
        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(TimeSpan)),
            new TimeSpan(0, 13, 10, 15, 0, 20),
            "'13:10:15.00002'");

        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(TimeSpan)),
            new TimeSpan(13, 10, 15) + TimeSpan.FromTicks(1),
            "'13:10:15.0000001'");

        // No fractional digit left at the mapping's precision
        var precision3Mapping = GetTypeMappingSource().FindMapping(typeof(TimeSpan), "time(3)")!;
        Test_GenerateSqlLiteral_helper(precision3Mapping, new TimeSpan(0, 13, 10, 15, 0, 500), "'13:10:15'");
        Test_GenerateSqlLiteral_helper(precision3Mapping, new TimeSpan(0, 13, 10, 15, 120, 500), "'13:10:15.12'");

        var precision1Mapping = GetTypeMappingSource().FindMapping(typeof(TimeSpan), "time(1)")!;
        Test_GenerateSqlLiteral_helper(precision1Mapping, new TimeSpan(0, 13, 10, 15, 50), "'13:10:15'");

        // With a value converter the provider value reaching the type mapping may not be a TimeSpan
        var convertedMapping = (RelationalTypeMapping)GetMapping(typeof(TimeSpan)).WithComposedConverter(new TimeSpanToStringConverter());
        Assert.Equal("'13:10:15.5000000'", convertedMapping.GenerateSqlLiteral(new TimeSpan(0, 13, 10, 15, 500)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    [InlineData(25)]
    public void Timespan_literal_throws_for_out_of_range_value(double hours)
    {
        var typeMapping = GetMapping(typeof(TimeSpan));
        var value = TimeSpan.FromHours(hours);

        var exception = Assert.Throws<OverflowException>(
            () => typeMapping.GenerateSqlLiteral(value));

        Assert.Equal(SqlServerStrings.TimeSpanLiteralOutOfRange(value), exception.Message);
    }

    [Fact]
    public void Timespan_literal_generated_for_boundary_values()
    {
        var typeMapping = GetMapping(typeof(TimeSpan));

        Assert.Equal("'00:00:00'", typeMapping.GenerateSqlLiteral(TimeSpan.Zero));
        Assert.Equal(
            "'23:59:59.9999999'",
            typeMapping.GenerateSqlLiteral(TimeSpan.FromDays(1) - TimeSpan.FromTicks(1)));
    }

    [Fact]
    public void Timespan_literal_throws_for_negative_tick()
    {
        var typeMapping = GetMapping(typeof(TimeSpan));

        Assert.Throws<OverflowException>(
            () => typeMapping.GenerateSqlLiteral(TimeSpan.FromTicks(-1)));
    }

    [Fact]
    public void Query_with_out_of_range_TimeSpan_constant_throws()
    {
        using var context = new TimeSpanLiteralContext();

        // Case 1: Negative TimeSpan must throw.
        var negativeQuery = context.Entities
            .Where(e => e.TimeSpan > TimeSpan.FromHours(-1));

        Assert.Throws<OverflowException>(
            () => negativeQuery.ToQueryString());

        // Case 2: A valid value must generate correct SQL.
        var validSql = context.Entities
            .Where(e => e.TimeSpan > TimeSpan.FromHours(1))
            .ToQueryString();

        Assert.Contains("'01:00:00'", validSql);

        // Case 3: A value outside the 24-hour range must throw.
        var invalidQuery = context.Entities
            .Where(e => e.TimeSpan > TimeSpan.FromHours(25));

        Assert.Throws<OverflowException>(
            () => invalidQuery.ToQueryString());
    }

    public override void DateTime_literal_generated_correctly()
    {
        Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(DateTime)),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.1234567Z'");

        Test_GenerateSqlLiteral_helper(
            GetMapping("date"),
            new DateTime(2015, 3, 12, 13, 36, 37, 371, DateTimeKind.Utc),
            "'2015-03-12'");

        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime"),
            new DateTime(2015, 3, 12, 13, 36, 37, 371, DateTimeKind.Utc),
            "'2015-03-12T13:36:37.371'");

        Test_GenerateSqlLiteral_helper(
            GetMapping("smalldatetime"),
            new DateTime(2015, 3, 12, 13, 36, 37, 371, DateTimeKind.Utc),
            "'2015-03-12T13:36:37'");

        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.1234567Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(0)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(1)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.1Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(2)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.12Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(3)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.123Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(4)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.1234Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(5)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.12345Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(6)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.123456Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(7)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1234567),
            "'2015-03-12T13:36:37.1234567Z'");
        Test_GenerateSqlLiteral_helper(
            GetMapping("datetime2(7)"),
            new DateTime(2015, 3, 12, 13, 36, 37, DateTimeKind.Utc).AddTicks(1200000),
            "'2015-03-12T13:36:37.1200000Z'"); //should this really output trailing zeros?
    }

    public override void Float_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(float));

        Test_GenerateSqlLiteral_helper(typeMapping, float.NaN, "CAST(NaN AS real)");
        Test_GenerateSqlLiteral_helper(typeMapping, float.PositiveInfinity, "CAST(Infinity AS real)");
        Test_GenerateSqlLiteral_helper(typeMapping, float.NegativeInfinity, "CAST(-Infinity AS real)");
        Test_GenerateSqlLiteral_helper(typeMapping, float.MinValue, "CAST(-3.4028235E+38 AS real)");
        Test_GenerateSqlLiteral_helper(typeMapping, float.MaxValue, "CAST(3.4028235E+38 AS real)");
    }

    public override void Long_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(long));

        Test_GenerateSqlLiteral_helper(typeMapping, long.MinValue, "CAST(-9223372036854775808 AS bigint)");
        Test_GenerateSqlLiteral_helper(typeMapping, long.MaxValue, "CAST(9223372036854775807 AS bigint)");
    }

    public override void Short_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(short));

        Test_GenerateSqlLiteral_helper(typeMapping, short.MinValue, "CAST(-32768 AS smallint)");
        Test_GenerateSqlLiteral_helper(typeMapping, short.MaxValue, "CAST(32767 AS smallint)");
    }

    [Fact]
    public virtual void SqlVariant_literal_generated_correctly()
    {
        var typeMapping = GetMapping("sql_variant");

        Test_GenerateSqlLiteral_helper(typeMapping, 1, "1");
    }

    public override void String_literal_generated_correctly()
    {
        Test_GenerateSqlLiteral_helper(GetMapping("nvarchar(max)"), "Text", "N'Text'");
        Test_GenerateSqlLiteral_helper(GetMapping("varchar(max)"), "Text", "'Text'");
    }

    [Fact]
    public virtual void String_Utf8()
    {
        var typeMappingSource = GetTypeMappingSource();

        var utf8StringMapping = typeMappingSource.FindMapping(typeof(string), "varchar(max)", unicode: true)!;
        Assert.Same(typeof(string), utf8StringMapping.ClrType);
        Assert.Equal("varchar(max)", utf8StringMapping.StoreType);
        Assert.True(utf8StringMapping.IsUnicode);
        Test_GenerateSqlLiteral_helper(utf8StringMapping, "Text", "'Text'");

        using var command = CreateTestCommand();
        var parameter = utf8StringMapping.CreateParameter(command, "foo", "hello");
        Assert.Equal(DbType.String, parameter.DbType);
    }

    [Fact]
    public virtual void Char_Utf8()
    {
        var typeMappingSource = GetTypeMappingSource();

        var utf8StringMapping = typeMappingSource.FindMapping(typeof(char), "varchar(max)", unicode: true)!;
        Assert.Same(typeof(char), utf8StringMapping.ClrType);
        Assert.Equal("varchar(max)", utf8StringMapping.StoreType);
        Assert.True(utf8StringMapping.IsUnicode);
        Test_GenerateSqlLiteral_helper(utf8StringMapping, "T", "'T'");

        using var command = CreateTestCommand();
        var parameter = utf8StringMapping.CreateParameter(command, "foo", "h");
        Assert.Equal(DbType.String, parameter.DbType);
    }

    [Theory, InlineData("<r>a</r>", "<r>a</r>"), InlineData("<?xml version=\"1.0\" encoding=\"utf-8\"?><r>a</r>", "<r>a</r>"),
     InlineData(" <?xml version=\"1.0\" encoding=\"utf-8\" ?> <r>a</r>", " <r>a</r>"),
     InlineData(
         "<?xml version=\"1.1\" encoding=\"utf-8\"?><?xml-stylesheet href=\"s.xsl\"?><r>a</r>",
         "<?xml-stylesheet href=\"s.xsl\"?><r>a</r>"), InlineData("", ""), InlineData("text fragment", "text fragment"),
     InlineData("<a/><b/>", "<a/><b/>")]
    // The XML declaration is removed so the value can be sent as a string without an encoding conflict.
    // The declaration's closing '>' is found even when a space precedes it, and any leading whitespace is dropped too.
    // Only the declaration is removed; a following stylesheet PI and the rest are kept verbatim.
    // Content after the prolog is sent verbatim, so the original formatting is preserved.
    public virtual void Xml_parameter_is_sent_as_string_with_prolog_removed(string value, string expected)
    {
        var mapping = GetMapping("xml");
        Assert.Equal("xml", mapping.StoreType);

        using var command = CreateTestCommand();
        var parameter = (SqlParameter)mapping.CreateParameter(command, "foo", value);

        Assert.Equal(SqlDbType.Xml, parameter.SqlDbType);

        // The value stays a string so it can still be rendered by the diagnostics logger.
        Assert.Equal(expected, parameter.Value);
        Assert.Equal(
            $"foo='{expected}' (Nullable = false) (Size = -1) (DbType = Xml)",
            parameter.FormatParameter(logParameterValues: true));
    }

    [Fact]
    public virtual void Xml_null_parameter_is_sent_as_SqlDbType_Xml()
    {
        var mapping = GetMapping("xml");

        using var command = CreateTestCommand();
        var parameter = (SqlParameter)mapping.CreateParameter(command, "foo", null, nullable: true);

        Assert.Equal(SqlDbType.Xml, parameter.SqlDbType);
        Assert.Equal(DBNull.Value, parameter.Value);
    }

    [Fact]
    public virtual void Xml_literal_is_generated_as_unicode()
        => Test_GenerateSqlLiteral_helper(GetMapping("xml"), "<r>\U0001F62D</r>", "N'<r>\U0001F62D</r>'");

    [Fact]
    public virtual void DateOnly_code_literal_generated_correctly()
    {
        var typeMapping = new DateOnlyTypeMapping("date");

        Test_GenerateCodeLiteral_helper(typeMapping, new DateOnly(2020, 3, 5), "new DateOnly(2020, 3, 5)");
    }

    [Fact]
    public virtual void TimeOnly_code_literal_generated_correctly()
    {
        var typeMapping = new TimeOnlyTypeMapping("time");

        Test_GenerateCodeLiteral_helper(typeMapping, new TimeOnly(12, 30, 10), "new TimeOnly(12, 30, 10)");
        Test_GenerateCodeLiteral_helper(typeMapping, new TimeOnly(12, 30, 10, 500), "new TimeOnly(12, 30, 10, 500)");

        Test_GenerateCodeLiteral_helper(
            typeMapping,
            new TimeOnly(12, 30, 10).Add(TimeSpan.FromTicks(10)),
            "new TimeOnly(12, 30, 10).Add(TimeSpan.FromTicks(10))");
        Test_GenerateCodeLiteral_helper(
            typeMapping,
            new TimeOnly(12, 30, 10, 500).Add(TimeSpan.FromTicks(10)),
            "new TimeOnly(12, 30, 10, 500).Add(TimeSpan.FromTicks(10))");
    }

    #region Vector

    [Fact]
    public virtual void Vector_null_parameter_is_sent_as_a_typed_null_with_configured_dimensions()
    {
        var mapping = GetMapping("vector(1536)");

        using var command = CreateTestCommand();
        var parameter = (SqlParameter)mapping.CreateParameter(command, "foo", null, nullable: true);

        Assert.Equal(SqlDbTypeExtensions.Vector, parameter.SqlDbType);
        var value = Assert.IsType<SqlVector<float>>(parameter.Value);
        Assert.True(value.IsNull);
        Assert.Equal(1536, value.Length);
    }

    [Fact]
    public virtual void Vector_comparer_compares_Memory()
    {
        var typeMapping = new SqlServerVectorTypeMapping(3);

        float[] array = [1, 2, 3];
        var vector1 = new SqlVector<float>(array);
        var vector2 = new SqlVector<float>(array);
        var vector3 = new SqlVector<float>(new float[] { 1, 2, 3 });

        Assert.True(typeMapping.Comparer.Equals(vector1, vector2));
        Assert.False(typeMapping.Comparer.Equals(vector1, vector3));
    }

    [Fact]
    public virtual void GenerateCodeLiteral_generates_vector_literal()
        => Test_GenerateCodeLiteral_helper(
            new SqlServerVectorTypeMapping(3),
            new SqlVector<float>(new float[] { 1, 2, 3 }),
            "new Microsoft.Data.SqlTypes.SqlVector<float>(new[] { 1f, 2f, 3f })");

    [Fact]
    public virtual void GenerateCodeLiteral_generates_null_vector_literal()
        => Test_GenerateCodeLiteral_helper(
            new SqlServerVectorTypeMapping(3),
            SqlVector<float>.CreateNull(3),
            "Microsoft.Data.SqlTypes.SqlVector<float>.CreateNull(3)");

    [Fact, UseCulture("de-DE")]
    public virtual void GenerateSqlLiteral_formats_vector_floats_with_the_invariant_culture()
        => Assert.Equal(
            "CAST('[1.5,2.5]' AS VECTOR(2))",
            new SqlServerVectorTypeMapping(2).GenerateSqlLiteral(new SqlVector<float>(new float[] { 1.5f, 2.5f })));

    [Fact]
    public virtual void Vector_default_provider_value_is_zero_vector_of_configured_dimensions()
    {
        var value = Assert.IsType<SqlVector<float>>(new SqlServerVectorTypeMapping(3).GetDefaultProviderValue());

        Assert.False(value.IsNull);
        Assert.Equal(3, value.Length);
        Assert.True(value.Memory.Span.TrimStart(0f).IsEmpty);
    }

    [Fact]
    public virtual void Vector_default_provider_value_is_null_without_dimensions()
        => Assert.Null(SqlServerVectorTypeMapping.Default.GetDefaultProviderValue());

    #endregion Vector

    public static RelationalTypeMapping GetMapping(string type)
        => GetTypeMappingSource().FindMapping(type)!;

    public static SqlServerTypeMappingSource GetTypeMappingSource()
        => new(
            TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<SqlServerSingletonOptions>());

    protected virtual void Test_GenerateCodeLiteral_helper(
        RelationalTypeMapping typeMapping,
        object value,
        string expectedCode)
    {
        var typeMappingSource = new SqlServerTypeMappingSource(
            TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<SqlServerSingletonOptions>());

        var csharpHelper = new CSharpHelper(typeMappingSource);

        Assert.Equal(expectedCode, csharpHelper.UnknownLiteral(value));
    }

    protected override DbContextOptions ContextOptions { get; }
        = new DbContextOptionsBuilder()
            .UseInternalServiceProvider(SqlServerFixture.DefaultServiceProvider)
            .UseSqlServer("Server=Dummy").Options;

    private sealed class TimeSpanLiteralContext : DbContext
    {
        public DbSet<TimeSpanLiteralEntity> Entities
            => Set<TimeSpanLiteralEntity>();

        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlServer(
                "Server=localhost;Database=TimeSpanManualTest;"
                + "User Id=sa;Password=NotUsed123!;"
                + "TrustServerCertificate=True");
    }

    private sealed class TimeSpanLiteralEntity
    {
        public int Id { get; set; }

        public TimeSpan TimeSpan { get; set; }
    }
}
