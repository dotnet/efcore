// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.InMemory.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

public class ValueConverterTest
{
    [Fact]
    public void Context_parameter_must_be_a_DbContext()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => new TestValueConverter(
                (Expression<Func<int, string, int>>)((value, _) => value),
                (Expression<Func<int, int>>)(value => value)));

        Assert.Contains(CoreStrings.InvalidValueConverterExpression, exception.Message);
    }

    public static readonly TheoryData<Func<ValueConverter, Expression>> ConstructorExpressions = new()
    {
        c => c.ConstructorExpression,
        c => c.ConstructorExpressionWithoutMappingHints,
        c => c.ConstructorExpressionForConversionOnly
    };

    [Theory, MemberData(nameof(ConstructorExpressions))]
    public void Constructor_expression_preserves_context_and_null_conversion(Func<ValueConverter, Expression> constructorExpression)
    {
        var converter = new NullConvertingConverter();
        Assert.NotNull(converter.ProviderValueSemantics);

        var recreated = Expression.Lambda<Func<ValueConverter<string, string>>>(constructorExpression(converter)).Compile()();

        // What a converter says about its provider values does not hold for nulls, so one that converts them says nothing.
        Assert.True(recreated.ConvertsNulls);
        Assert.Null(recreated.ProviderValueSemantics);
        Assert.Equal(2, recreated.ConvertToProviderExpression.Parameters.Count);
        Assert.Equal(2, recreated.ConvertFromProviderExpression.Parameters.Count);
    }

    [Fact]
    public void Context_free_converter_overrides_are_used_with_context()
    {
        var converter = new OverridingValueConverter();
        using var context = new DbContext(new DbContextOptions<DbContext>());
        Assert.Equal("override:3", converter.ConvertToProvider(3, context));
        Assert.Equal(42, converter.ConvertFromProvider("anything", context));
    }

    private sealed class NullConvertingConverter()
        : ValueConverter<string, string>(
            (value, _) => value, (value, _) => value, null, new ProviderValueSemantics(preservesEquality: true, preservesOrder: true))
    {
        public override bool ConvertsNulls
            => true;
    }

    private sealed class OverridingValueConverter()
        : ValueConverter<int, string>(v => v.ToString(), v => int.Parse(v))
    {
        public override Func<object?, DbContext?, object?> ConvertToProvider
            => (value, _) => "override:" + value;

        public override Func<object?, DbContext?, object?> ConvertFromProvider
            => (_, _) => 42;
    }

    private sealed class TestValueConverter(LambdaExpression convertToProviderExpression, LambdaExpression convertFromProviderExpression)
        : ValueConverter(convertToProviderExpression, convertFromProviderExpression, convertsNulls: false)
    {
        public override Func<object?, DbContext?, object?> ConvertToProvider
            => throw new NotImplementedException();

        public override Func<object?, DbContext?, object?> ConvertFromProvider
            => throw new NotImplementedException();

        public override Type ModelClrType
            => typeof(int);

        public override Type ProviderClrType
            => typeof(int);

        public override Expression ConstructorExpression
            => throw new NotImplementedException();
    }

    [Fact]
    public void Context_converter_accepts_null_and_composes_with_a_context_free_converter()
    {
        var converter = new ValueConverter<int, int>(
            (v, c) => v + ContextOffset(c),
            (v, c) => v - ContextOffset(c));
        var composed = converter.ComposeWith(new ValueConverter<int, string>(v => v.ToString(), v => int.Parse(v)));
        using var context = new ContextConvertersContext(
            new DbContextOptionsBuilder<ContextConvertersContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options,
            "A");

        Assert.Equal("3", composed.ConvertToProvider(2, context));
        Assert.Equal(2, composed.ConvertFromProvider("3", context));
        Assert.Equal("2", composed.ConvertToProvider(2, null));
        Assert.Equal(2, composed.ConvertFromProvider("2", null));
        Assert.Null(composed.ConvertToProvider(null, context));
        Assert.Null(composed.ConvertFromProvider(null, context));
        Assert.Equal("2", composed.ConvertToProvider(2, null));

        var contextSecond = new ValueConverter<string, int>(v => int.Parse(v), v => v.ToString()).ComposeWith(converter);
        Assert.Equal(3, contextSecond.ConvertToProvider("2", context));
        Assert.Equal("2", contextSecond.ConvertFromProvider(3, context));
        Assert.Equal(2, contextSecond.ConvertToProvider("2", null));

        var both = converter.ComposeWith(new ValueConverter<int, string>(
            (v, c) => (v + ContextOffset(c)).ToString(),
            (v, c) => int.Parse(v) - ContextOffset(c)));
        Assert.Equal("4", both.ConvertToProvider(2, context));
        Assert.Equal(2, both.ConvertFromProvider("4", context));
        Assert.Equal("2", both.ConvertToProvider(2, null));
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Context_converter_uses_the_executing_in_memory_context(bool async)
    {
        var options = new DbContextOptionsBuilder<ContextConvertersContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using var first = new ContextConvertersContext(options, "A");
        using var second = new ContextConvertersContext(options, "B");

        Assert.Same(first.Model, second.Model);
        first.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
        if (async)
        {
            await first.SaveChangesAsync();
        }
        else
        {
            first.SaveChanges();
        }

        var result = async
            ? await second.Set<ContextConvertedEntity>().AsNoTracking().SingleAsync()
            : second.Set<ContextConvertedEntity>().AsNoTracking().Single();
        Assert.Equal("xAB", result.Value);

        second.Add(new ContextConvertedEntity { Id = 2, Value = "y" });
        if (async)
        {
            await second.SaveChangesAsync();
        }
        else
        {
            second.SaveChanges();
        }

        result = async
            ? await first.Set<ContextConvertedEntity>().AsNoTracking().SingleAsync(e => e.Id == 2)
            : first.Set<ContextConvertedEntity>().AsNoTracking().Single(e => e.Id == 2);
        Assert.Equal("yBA", result.Value);
    }

    [Fact]
    public void Context_aware_conversion_can_be_configured_with_provider_value_semantics()
    {
        var semantics = new ProviderValueSemantics(preservesEquality: true, preservesOrder: false);
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.Value)
            .HasConversion<string>((v, c) => AppendContext(v, c), (v, c) => AppendContext(v, c), semantics);

        var property = modelBuilder.FinalizeModel().FindEntityType(typeof(ContextConvertedEntity))!.FindProperty(
            nameof(ContextConvertedEntity.Value))!;
        var converter = property.GetValueConverter()!;

        Assert.Same(semantics, converter.ProviderValueSemantics);
        Assert.Same(semantics, property.GetTypeMapping().ProviderValueSemantics);
        Assert.Equal("a-", converter.ConvertToProvider("a", null));
        Assert.Equal("b-", converter.ConvertFromProvider("b", null));
    }

    private static int ContextOffset(DbContext? context)
        => context == null ? 0 : 1;

    private static string AppendContext(string value, DbContext? context)
        => value + ((context as ContextConvertersContext)?.Marker ?? "-");

    private sealed class ContextConvertersContext(DbContextOptions<ContextConvertersContext> options, string marker)
        : DbContext(options)
    {
        public string Marker { get; } = marker;

        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.Value)
                .HasConversion<string>((v, c) => AppendContext(v, c), (v, c) => AppendContext(v, c));
    }

    private sealed class ContextConvertedEntity
    {
        public int Id { get; set; }
        public string Value { get; set; } = "";
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Value_converters_are_run_for_in_memory_database(bool async)
    {
        using (var context = new InMemoryConvertersContext())
        {
            await context.AddAsync(
                new Person
                {
                    Id = async ? 1 : 2,
                    ConvertedGoingIn = new DateTime(2015, 1, 10, 8, 8, 8, DateTimeKind.Local),
                    ConvertedComingOut = new DateTime(2015, 1, 10, 9, 9, 9, DateTimeKind.Local)
                });

            Assert.Equal(1, async ? await context.SaveChangesAsync() : context.SaveChanges());
        }

        using (var context = new InMemoryConvertersContext())
        {
            var person = context.Set<Person>().Find(async ? 1L : 2L);
            Assert.NotNull(person);

            Assert.Equal(DateTimeKind.Utc, person.ConvertedGoingIn.Kind);
            Assert.Equal(new DateTime(2015, 1, 10, 8, 8, 8, DateTimeKind.Utc), person.ConvertedGoingIn);

            Assert.Equal(DateTimeKind.Utc, person.ConvertedComingOut.Kind);
            Assert.Equal(new DateTime(2015, 1, 10, 9, 9, 9, DateTimeKind.Utc), person.ConvertedComingOut);
        }
    }

    private class InMemoryConvertersContext : DbContext
    {
        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseInMemoryDatabase(nameof(ValueComparerTest));

        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Person>(b =>
            {
                b.Property(o => o.ConvertedComingOut)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

                b.Property(o => o.ConvertedGoingIn)
                    .HasConversion(v => DateTime.SpecifyKind(v, DateTimeKind.Utc), v => v);
            });
    }

    private class Person
    {
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public long Id { get; set; }

        public DateTime ConvertedGoingIn { get; set; }
        public DateTime ConvertedComingOut { get; set; }
    }

    private static readonly ValueConverter<uint, int> _uIntToInt
        = new CastingConverter<uint, int>();

    [Fact]
    public void Can_access_raw_converters()
    {
        Assert.Same(_uIntToInt.ConvertFromProviderExpression, ((ValueConverter)_uIntToInt).ConvertFromProviderExpression);
        Assert.Same(_uIntToInt.ConvertToProviderExpression, ((ValueConverter)_uIntToInt).ConvertToProviderExpression);

        Assert.Equal(1, _uIntToInt.ConvertToProviderExpression.Compile().WithoutContext()(1));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProviderExpression.Compile().WithoutContext()(1));

        Assert.Equal(-1, _uIntToInt.ConvertToProviderExpression.Compile().WithoutContext()(uint.MaxValue));
        Assert.Equal(uint.MaxValue, _uIntToInt.ConvertFromProviderExpression.Compile().WithoutContext()(-1));
    }

    [Fact]
    public void Can_convert_exact_types_with_non_nullable_converter()
    {
        Assert.Equal(1, _uIntToInt.ConvertToProvider((uint)1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider(1, null));

        Assert.Equal(-1, _uIntToInt.ConvertToProvider(uint.MaxValue, null));
        Assert.Equal(uint.MaxValue, _uIntToInt.ConvertFromProvider(-1, null));
    }

    [Fact]
    public void Can_convert_nullable_types_with_non_nullable_converter()
    {
        Assert.Equal(1, _uIntToInt.ConvertToProvider((uint?)1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider((int?)1, null));

        Assert.Equal(-1, _uIntToInt.ConvertToProvider((uint?)uint.MaxValue, null));
        Assert.Equal(uint.MaxValue, _uIntToInt.ConvertFromProvider((int?)-1, null));
    }

    [Fact]
    public void Can_convert_non_exact_types_with_non_nullable_converter()
    {
        Assert.Equal(1, _uIntToInt.ConvertToProvider((ushort)1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider((short)1, null));

        Assert.Equal(1, _uIntToInt.ConvertToProvider((ulong)1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider((long)1, null));

        Assert.Equal(1, _uIntToInt.ConvertToProvider(1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider(1, null));
    }

    [Fact]
    public void Can_convert_non_exact_nullable_types_with_non_nullable_converter()
    {
        Assert.Equal(1, _uIntToInt.ConvertToProvider((ushort?)1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider((short?)1, null));

        Assert.Equal(1, _uIntToInt.ConvertToProvider((ulong?)1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider((long?)1, null));

        Assert.Equal(1, _uIntToInt.ConvertToProvider((int?)1, null));
        Assert.Equal((uint)1, _uIntToInt.ConvertFromProvider((int?)1, null));
    }

    [Fact]
    public void Can_handle_nulls_with_non_nullable_converter()
    {
        Assert.Null(_uIntToInt.ConvertToProvider(null, null));
        Assert.Null(_uIntToInt.ConvertFromProvider(null, null));
    }

    private static readonly ValueConverter<uint?, int?> _nullableUIntToNullableInt
        = new CastingConverter<uint?, int?>();

    [Fact]
    public void Can_convert_exact_types_with_nullable_converter()
    {
        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider((uint?)1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider((int?)1, null));

        Assert.Equal((int?)-1, _nullableUIntToNullableInt.ConvertToProvider((uint?)uint.MaxValue, null));
        Assert.Equal((uint?)uint.MaxValue, _nullableUIntToNullableInt.ConvertFromProvider((int?)-1, null));
    }

    [Fact]
    public void Can_convert_non_nullable_types_with_nullable_converter()
    {
        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider((uint?)1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider((int?)1, null));

        Assert.Equal((int?)-1, _nullableUIntToNullableInt.ConvertToProvider((uint?)uint.MaxValue, null));
        Assert.Equal((uint?)uint.MaxValue, _nullableUIntToNullableInt.ConvertFromProvider((int?)-1, null));
    }

    [Fact]
    public void Can_convert_non_exact_types_with_nullable_converter()
    {
        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider((ushort?)1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider((short?)1, null));

        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider((ulong?)1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider((long?)1, null));

        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider((int?)1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider((int?)1, null));
    }

    [Fact]
    public void Can_convert_non_exact_nullable_types_with_nullable_converter()
    {
        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider((ushort)1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider((short)1, null));

        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider((ulong)1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider((long)1, null));

        Assert.Equal((int?)1, _nullableUIntToNullableInt.ConvertToProvider(1, null));
        Assert.Equal((uint?)1, _nullableUIntToNullableInt.ConvertFromProvider(1, null));
    }

    [Fact]
    public void Can_handle_nulls_with_nullable_converter()
    {
        Assert.Null(_nullableUIntToNullableInt.ConvertToProvider(null, null));
        Assert.Null(_nullableUIntToNullableInt.ConvertFromProvider(null, null));
    }

    [Fact]
    public void Can_cast_between_numeric_types()
    {
        var types = new[]
        {
            typeof(sbyte),
            typeof(short),
            typeof(int),
            typeof(long),
            typeof(byte),
            typeof(ushort),
            typeof(uint),
            typeof(ulong),
            typeof(char),
            typeof(double),
            typeof(float),
            typeof(decimal),
            typeof(sbyte?),
            typeof(short?),
            typeof(int?),
            typeof(long?),
            typeof(byte?),
            typeof(ushort?),
            typeof(uint?),
            typeof(ulong?),
            typeof(char?),
            typeof(double?),
            typeof(float?),
            typeof(decimal?)
        };

        foreach (var fromType in types)
        {
            foreach (var toType in types)
            {
                var converter = (ValueConverter)Activator.CreateInstance(
                    typeof(CastingConverter<,>).MakeGenericType(fromType, toType),
                    [null])!;

                var resultToProvider = Expression.Lambda<Func<object>>(
                        Expression.Convert(
                            Expression.Invoke(
                                converter.ConvertToProviderExpression,
                                Expression.Convert(
                                    Expression.Constant(1), fromType),
                                Expression.Constant(null, typeof(DbContext))),
                            typeof(object)))
                    .Compile()();

                Assert.Same(toType.UnwrapNullableType(), resultToProvider.GetType());

                var resultFromProvider = Expression.Lambda<Func<object>>(
                        Expression.Convert(
                            Expression.Invoke(
                                converter.ConvertFromProviderExpression,
                                Expression.Convert(
                                    Expression.Constant(1), toType),
                                Expression.Constant(null, typeof(DbContext))),
                            typeof(object)))
                    .Compile()();

                Assert.Same(fromType.UnwrapNullableType(), resultFromProvider.GetType());
            }
        }
    }

    private static readonly ValueConverter<int, string> _intToString
        = new(v => v.ToString(), v => ConvertToInt(v));

    private static int ConvertToInt(string v)
        => int.TryParse(v, out var result) ? result : 0;

    private static readonly ValueConverter<Beatles, int> _enumToNumber
        = new EnumToNumberConverter<Beatles, int>();

    [Fact]
    public void Can_convert_compose_to_strings()
    {
        var converter
            = ((ValueConverter<Beatles, string>)_enumToNumber.ComposeWith(_intToString))
            .ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal("7", converter(Beatles.John));
        Assert.Equal("4", converter(Beatles.Paul));
        Assert.Equal("1", converter(Beatles.George));
        Assert.Equal("-1", converter(Beatles.Ringo));
        Assert.Equal("77", converter((Beatles)77));
        Assert.Equal("0", converter(default));
    }

    [Fact]
    public void Can_convert_compose_to_strings_object()
    {
        var converter = _enumToNumber.ComposeWith(_intToString).ConvertToProvider.WithoutContext();

        Assert.Equal("7", converter(Beatles.John));
        Assert.Equal("4", converter(Beatles.Paul));
        Assert.Equal("1", converter(Beatles.George));
        Assert.Equal("-1", converter(Beatles.Ringo));
        Assert.Equal("77", converter((Beatles)77));
        Assert.Equal("0", converter(default(Beatles)));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_compose_to_enums()
    {
        var converter
            = ((ValueConverter<Beatles, string>)_enumToNumber.ComposeWith(_intToString))
            .ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter("7"));
        Assert.Equal(Beatles.Paul, converter("4"));
        Assert.Equal(Beatles.George, converter("1"));
        Assert.Equal(Beatles.Ringo, converter("-1"));
        Assert.Equal((Beatles)77, converter("77"));
        Assert.Equal(default, converter("0"));
    }

    [Fact]
    public void Can_convert_compose_to_enums_object()
    {
        var converter = _enumToNumber.ComposeWith(_intToString).ConvertFromProvider.WithoutContext();

        Assert.Equal(Beatles.John, converter("7"));
        Assert.Equal(Beatles.Paul, converter("4"));
        Assert.Equal(Beatles.George, converter("1"));
        Assert.Equal(Beatles.Ringo, converter("-1"));
        Assert.Equal((Beatles)77, converter("77"));
        Assert.Equal(default(Beatles), converter("0"));
        Assert.Null(converter(null));
    }

    private enum Beatles
    {
        John = 7,
        Paul = 4,
        George = 1,
        Ringo = -1
    }

    [Fact]
    public void Cannot_compose_converters_with_mismatched_types()
        => Assert.Equal(
            CoreStrings.ConvertersCannotBeComposed("Beatles", "int", "uint", "int"),
            Assert.Throws<ArgumentException>(() => _enumToNumber.ComposeWith(_uIntToInt)).Message);

    [Fact]
    public void Can_compose_with_collection_to_JSON_converter_when_provider_type_is_a_list()
        => AssertComposedWithJsonCollection(
            new ValueConverter<List<Beatles>, List<int>>(
                v => v.Select(e => (int)e).ToList(),
                v => v.Select(e => (Beatles)e).ToList()),
            new CollectionToJsonStringConverter<int>(
                new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance)),
            "[7,4]");

    [Fact]
    public void Can_compose_with_collection_to_JSON_converter_when_provider_type_is_an_array()
        => AssertComposedWithJsonCollection(
            new ValueConverter<List<Beatles>, int[]>(
                v => v.Select(e => (int)e).ToArray(),
                v => v.Select(e => (Beatles)e).ToList()),
            new CollectionToJsonStringConverter<int>(
                new JsonCollectionOfStructsReaderWriter<int[], int>(JsonInt32ReaderWriter.Instance)),
            "[7,4]");

    [Fact]
    public void Can_compose_with_collection_to_JSON_converter_when_provider_type_is_a_list_interface()
        => AssertComposedWithJsonCollection(
            new ValueConverter<List<Beatles>, IList<int>>(
                v => v.Select(e => (int)e).ToList(),
                v => v.Select(e => (Beatles)e).ToList()),
            new CollectionToJsonStringConverter<int>(
                new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance)),
            "[7,4]");

    [Fact]
    public void Can_compose_with_collection_to_JSON_converter_when_provider_type_is_a_list_of_nullable_values()
        => AssertComposedWithJsonCollection(
            new ValueConverter<List<Beatles>, List<int?>>(
                v => v.Select(e => (int?)e).ToList(),
                v => v.Select(e => (Beatles)e!.Value).ToList()),
            new CollectionToJsonStringConverter<int?>(
                new JsonCollectionOfNullableStructsReaderWriter<List<int?>, int>(JsonInt32ReaderWriter.Instance)),
            "[7,4]");

    [Fact]
    public void Can_compose_with_collection_to_JSON_converter_when_provider_type_is_a_list_of_references()
        => AssertComposedWithJsonCollection(
            new ValueConverter<List<Beatles>, List<string>>(
                v => v.Select(e => e.ToString()).ToList(),
                v => v.Select(e => Enum.Parse<Beatles>(e)).ToList()),
            new CollectionToJsonStringConverter<string>(
                new JsonCollectionOfReferencesReaderWriter<List<string>, string>(JsonStringReaderWriter.Instance)),
            """["John","Paul"]""");

    [Fact]
    public void Can_compose_with_derived_collection_to_JSON_converter()
        => AssertComposedWithJsonCollection(
            new ValueConverter<List<Beatles>, List<int>>(
                v => v.Select(e => (int)e).ToList(),
                v => v.Select(e => (Beatles)e).ToList()),
            new DerivedCollectionToJsonStringConverter(
                new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance)),
            "[7,4]");

    [Fact]
    public void Composing_converter_keeps_collection_comparer_when_model_type_can_hold_its_snapshot()
    {
        var comparer = new ListOfValueTypesComparer<List<int>, int>(new ValueComparer<int>(false));
        var mapping = new InMemoryTypeMapping(typeof(IEnumerable<int>), comparer, comparer);

        var composed = mapping.WithComposedConverter(
            new ValueConverter<List<int>, IEnumerable<int>>(v => v, v => v.ToList()));

        Assert.Same(comparer, composed.Comparer);
        Assert.Same(comparer, composed.KeyComparer);
    }

    [Fact]
    public void Composing_converter_drops_collection_comparer_when_model_type_cannot_hold_its_snapshot()
    {
        var comparer = new ListOfValueTypesComparer<List<int>, int>(new ValueComparer<int>(false));
        var mapping = new InMemoryTypeMapping(typeof(IEnumerable<int>), comparer, comparer);

        // IEnumerable<int> is assignable from int[], but the comparer snapshots into a List<int>
        var composed = mapping.WithComposedConverter(
            new ValueConverter<int[], IEnumerable<int>>(v => v, v => v.ToArray()));

        Assert.IsNotType<ListOfValueTypesComparer<List<int>, int>>(composed.Comparer);
        Assert.IsNotType<ListOfValueTypesComparer<List<int>, int>>(composed.KeyComparer);
    }

    [Fact]
    public void Composing_converter_checks_the_comparer_and_the_key_comparer_independently()
    {
        var listComparer = new ListOfValueTypesComparer<List<int>, int>(new ValueComparer<int>(false));
        var arrayComparer = new ListOfValueTypesComparer<int[], int>(new ValueComparer<int>(false));
        var mapping = new InMemoryTypeMapping(typeof(IEnumerable<int>), listComparer, arrayComparer);

        var composed = mapping.WithComposedConverter(
            new ValueConverter<int[], IEnumerable<int>>(v => v, v => v.ToArray()));

        Assert.IsNotType<ListOfValueTypesComparer<List<int>, int>>(composed.Comparer);
        Assert.Same(arrayComparer, composed.KeyComparer);
    }

    [Fact]
    public void Composing_converters_in_succession_drops_collection_comparer_that_cannot_hold_its_snapshot()
    {
        var comparer = new ListOfValueTypesComparer<List<int>, int>(new ValueComparer<int>(false));
        var mapping = new InMemoryTypeMapping(
            typeof(IEnumerable<int>), comparer, comparer,
            new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance));

        var once = mapping.WithComposedConverter(
            new ValueConverter<IEnumerable<int>, IEnumerable<int>>(v => v, v => v));

        // The comparer still applies, and the composed JSON reader/writer no longer exposes the collection that it creates
        Assert.Same(comparer, once.Comparer);
        Assert.IsNotAssignableFrom<IJsonCollectionReaderWriter>(once.JsonValueReaderWriter);

        var twice = once.WithComposedConverter(
            new ValueConverter<int[], IEnumerable<int>>(v => v, v => v.ToArray()));

        Assert.IsNotType<ListOfValueTypesComparer<List<int>, int>>(twice.Comparer);
        Assert.IsNotType<ListOfValueTypesComparer<List<int>, int>>(twice.KeyComparer);
    }

    [Fact]
    public void Composing_converter_drops_collection_comparer_that_cannot_hold_its_snapshot_with_custom_JSON_reader_writer()
    {
        var comparer = new ListOfValueTypesComparer<List<int>, int>(new ValueComparer<int>(false));
        var mapping = new InMemoryTypeMapping(typeof(IEnumerable<int>), comparer, comparer, new CustomEnumerableReaderWriter());

        var composed = mapping.WithComposedConverter(
            new ValueConverter<int[], IEnumerable<int>>(v => v, v => v.ToArray()));

        Assert.IsNotType<ListOfValueTypesComparer<List<int>, int>>(composed.Comparer);
        Assert.IsNotType<ListOfValueTypesComparer<List<int>, int>>(composed.KeyComparer);
    }

    private class CustomEnumerableReaderWriter : JsonValueReaderWriter<IEnumerable<int>>
    {
        public override IEnumerable<int> FromJsonTyped(
            ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => throw new NotSupportedException();

        public override void ToJsonTyped(Utf8JsonWriter writer, IEnumerable<int> value, DbContext? context = null)
            => throw new NotSupportedException();

        private readonly Expression<Func<CustomEnumerableReaderWriter>> _instanceLambda = () => new CustomEnumerableReaderWriter();

        public override Expression ConstructorExpression
            => _instanceLambda.Body;
    }

    private class DerivedCollectionToJsonStringConverter(JsonValueReaderWriter readerWriter)
        : CollectionToJsonStringConverter<int>(readerWriter);

    private static void AssertComposedWithJsonCollection(ValueConverter first, ValueConverter second, string json)
    {
        var converter = first.ComposeWith(second);

        Assert.Equal(typeof(List<Beatles>), converter.ModelClrType);
        Assert.Equal(typeof(string), converter.ProviderClrType);
        Assert.Equal(json, converter.ConvertToProvider(new List<Beatles> { Beatles.John, Beatles.Paul }, null));
        Assert.Equal(new List<Beatles> { Beatles.John, Beatles.Paul }, converter.ConvertFromProvider(json, null));
    }

    [Fact]
    public void Cannot_compose_with_collection_to_JSON_converter_whose_reader_writer_cannot_create_the_collection()
    {
        var first = new ValueConverter<List<Beatles>, HashSet<int>>(
            v => v.Select(e => (int)e).ToHashSet(),
            v => v.Select(e => (Beatles)e).ToList());

        // The JSON reader/writer adds elements through IList<int>, so it can't create a HashSet<int>.
        var second = new CollectionToJsonStringConverter<int>(
            new JsonCollectionOfStructsReaderWriter<HashSet<int>, int>(JsonInt32ReaderWriter.Instance));

        Assert.Equal(
            CoreStrings.ConvertersCannotBeComposedForJsonCollection(
                "List<Beatles>", "HashSet<int>", "IEnumerable<int>", "string", "List<int>"),
            Assert.Throws<ArgumentException>(() => first.ComposeWith(second)).Message);
    }

    [Fact]
    public void Cannot_compose_with_collection_to_JSON_converter_whose_reader_writer_creates_another_collection_type()
    {
        var first = new ValueConverter<List<Beatles>, List<int>>(
            v => v.Select(e => (int)e).ToList(),
            v => v.Select(e => (Beatles)e).ToList());

        // The JSON reader/writer creates an int[], which can't be cast to List<int>.
        var second = new CollectionToJsonStringConverter<int>(
            new JsonCollectionOfStructsReaderWriter<int[], int>(JsonInt32ReaderWriter.Instance));

        Assert.Equal(
            CoreStrings.ConvertersCannotBeComposedForJsonCollection("List<Beatles>", "List<int>", "IEnumerable<int>", "string", "int[]"),
            Assert.Throws<ArgumentException>(() => first.ComposeWith(second)).Message);
    }

    [Fact]
    public void Cannot_compose_with_collection_to_JSON_converter_when_provider_type_has_another_element_type()
    {
        var first = new ValueConverter<List<Beatles>, List<long>>(
            v => v.Select(e => (long)e).ToList(),
            v => v.Select(e => (Beatles)e).ToList());

        var second = new CollectionToJsonStringConverter<int>(
            new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance));

        Assert.Equal(
            CoreStrings.ConvertersCannotBeComposed("List<Beatles>", "List<long>", "IEnumerable<int>", "string"),
            Assert.Throws<ArgumentException>(() => first.ComposeWith(second)).Message);
    }

    [Fact]
    public void Cannot_compose_converters_when_provider_type_is_only_assignable_to_the_next_model_type()
    {
        var first = new ValueConverter<List<Beatles>, List<int>>(
            v => v.Select(e => (int)e).ToList(),
            v => v.Select(e => (Beatles)e).ToList());

        // Reading back would cast whatever the second converter creates to List<int>, which isn't known to be safe.
        var second = new ValueConverter<IEnumerable<int>, string>(
            v => string.Join(",", v),
            v => new[] { v.Length });

        Assert.Equal(
            CoreStrings.ConvertersCannotBeComposed("List<Beatles>", "List<int>", "IEnumerable<int>", "string"),
            Assert.Throws<ArgumentException>(() => first.ComposeWith(second)).Message);
    }

#pragma warning disable xUnit1013 // Public method should be marked as test
    public static void OrderingTest<TModel, TProvider>(
#pragma warning restore xUnit1013 // Public method should be marked as test
        ValueConverter<TModel, TProvider> converter,
        params TModel[] values)
    {
        var convertToProvider = converter.ConvertToProviderExpression.Compile().WithoutContext();
        var convertFromProvider = converter.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(
            values,
            values.Select(v => convertToProvider(v))
                .OrderBy(v => v).ToList()
                .Select(v => convertFromProvider(v))
                .ToArray());
    }

#pragma warning disable xUnit1013 // Public method should be marked as test
    public static void OrderingTest<TModel>(
#pragma warning restore xUnit1013 // Public method should be marked as test
        ValueConverter<TModel, byte[]> converter,
        params TModel[] values)
    {
        var convertToProvider = converter.ConvertToProviderExpression.Compile().WithoutContext();
        var convertFromProvider = converter.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(
            values,
            values.Select(v => convertToProvider(v))
                .OrderBy(v => v, new BytesComparer()).ToList()
                .Select(v => convertFromProvider(v))
                .ToArray());
    }

    private class BytesComparer : IComparer<byte[]>
    {
        public int Compare(byte[]? x, byte[]? y)
            => StructuralComparisons.StructuralComparer.Compare(x, y);
    }
}

internal static class ValueConverterTestExtensions
{
    public static Func<TIn, TOut> WithoutContext<TIn, TOut>(this Func<TIn, DbContext?, TOut> converter)
        => value => converter(value, null);
}
