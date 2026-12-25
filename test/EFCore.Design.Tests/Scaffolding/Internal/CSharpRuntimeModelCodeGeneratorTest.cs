// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Scaffolding.Internal;

public class CSharpRuntimeModelCodeGeneratorTest
{
    [Theory]
    [InlineData(typeof(ConstructorOnlyReaderWriter), false)]
    [InlineData(typeof(ConstructorOnlyReaderWriter), true)]
    [InlineData(typeof(SingletonReaderWriter), false)]
    [InlineData(typeof(SingletonReaderWriter), true)]
    public void Unused_default_json_readers_preserve_activation(Type readerWriterType, bool nativeAot)
    {
        var model = new RuntimeModel(
            skipDetectChanges: false,
            modelId: Guid.Empty,
            entityTypeCount: 0,
            typeConfigurationCount: 1);
        model.AddTypeMappingConfiguration(typeof(string), jsonValueReaderWriterType: readerWriterType);

        using var runtimeServices = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider();
        runtimeServices.GetRequiredService<IModelRuntimeInitializer>().Initialize(model);

        var compiledType = CompileModel(model, nativeAot);
        var initialize = compiledType.GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var dependency = Assert.Single(initialize.GetCustomAttributes<DynamicDependencyAttribute>());

        Assert.Equal(readerWriterType, dependency.Type);
        Assert.Equal(
            DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties,
            dependency.MemberTypes);

        var compiledModel = (IModel)compiledType.GetProperty("Instance")!.GetValue(null)!;
        Assert.Empty(compiledModel.GetEntityTypes());
        Assert.Equal(
            readerWriterType,
            compiledModel.FindTypeMappingConfiguration(typeof(string))!.GetJsonValueReaderWriterType());

        var mapping = runtimeServices.GetRequiredService<ITypeMappingSource>().FindMapping(typeof(string), compiledModel);
        Assert.NotNull(mapping);

        var reader = mapping.JsonValueReaderWriter;
        Assert.NotNull(reader);
        Assert.Equal(readerWriterType, reader.GetType());
        Assert.Equal("\"value\"", reader.ToJsonString("value", context: null));
        Assert.Equal("value", reader.FromJsonString("\"value\""));

        if (readerWriterType == typeof(SingletonReaderWriter))
        {
            Assert.Same(SingletonReaderWriter.Instance, reader);
        }
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public void Compiled_model_preserves_element_reader_without_type_annotation(bool typeMappingDefault, bool nativeAot)
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<Int32AsStringReaderWriter>();
                }
            });
        var elementBuilder = builder.Entity<CollectionOwner>().PrimitiveCollection(e => e.Values).ElementType();
        if (!typeMappingDefault)
        {
            elementBuilder.HasJsonValueReaderWriter<Int32AsStringReaderWriter>();
        }

        var compiledType = CompileModel(builder.FinalizeModel(designTime: true), nativeAot);
        var compiledModel = (IModel)compiledType.GetProperty("Instance")!.GetValue(null)!;

        using var runtimeServices = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider();
        runtimeServices.GetRequiredService<IModelRuntimeInitializer>().Initialize(compiledModel);
        var compiledProperty = compiledModel.FindEntityType(typeof(CollectionOwner))!.FindProperty(nameof(CollectionOwner.Values))!;
        var element = compiledProperty.GetElementType()!;

        Assert.Null(element[CoreAnnotationNames.JsonValueReaderWriterType]);
        var mapping = compiledProperty.GetTypeMapping();
        Assert.IsType<Int32AsStringReaderWriter>(element.GetTypeMapping().JsonValueReaderWriter);
        var elementReader = Assert.IsType<Int32AsStringReaderWriter>(element.GetJsonValueReaderWriter());
        Assert.Equal("\"42\"", elementReader.ToJsonString(42, context: null));
        using var command = new Microsoft.Data.Sqlite.SqliteCommand();
        Assert.Equal(
            "42",
            ((RelationalTypeMapping)element.GetTypeMapping()).CreateParameter(command, "p", 42).Value);
        var readerWriter = mapping.JsonValueReaderWriter!;
        Assert.Equal("[\"42\",\"43\"]", readerWriter.ToJsonString(new List<int> { 42, 43 }, context: null));
        Assert.Equal(new List<int> { 42, 43 }, Assert.IsAssignableFrom<IEnumerable<int>>(readerWriter.FromJsonString("[\"42\",\"43\"]")));
        if (typeMappingDefault)
        {
            Assert.IsType<Int32AsStringReaderWriter>(
                compiledModel.FindEntityType(typeof(CollectionOwner))!.FindProperty(nameof(CollectionOwner.Id))!.GetTypeMapping()
                    .JsonValueReaderWriter);
            Assert.Equal("\"42\"", mapping.ElementTypeMapping!.JsonValueReaderWriter!.ToJsonString(42, context: null));
        }
    }

    [Fact]
    public void Compiled_model_can_be_generated_multiple_times_for_the_same_model()
    {
        var modelBuilder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<PrivateSetterEntity>();
        var model = modelBuilder.FinalizeModel(designTime: true);
        var runtimeModel = (IRuntimeModel)model;

        using var designServices = (ServiceProvider)SqliteTestHelpers.Instance
            .CreateDesignServiceProvider("Microsoft.EntityFrameworkCore.Sqlite");
        var generator = designServices.GetRequiredService<ICompiledModelCodeGeneratorSelector>();
        var firstOptions = new CompiledModelCodeGenerationOptions
        {
            ContextType = typeof(DbContext),
            ModelNamespace = "FirstNamespace",
            ProviderName = "Microsoft.EntityFrameworkCore.Sqlite",
            ForNativeAot = true
        };

        generator.Select(firstOptions).GenerateModel(model, firstOptions);

        var firstAccessors = runtimeModel.GetUnsafeAccessors();
        Assert.NotEmpty(firstAccessors);
        Assert.All(firstAccessors.Values, accessor => Assert.Equal("FirstNamespace", accessor.Namespace));

        var secondOptions = new CompiledModelCodeGenerationOptions
        {
            ContextType = typeof(DbContext),
            ModelNamespace = "SecondNamespace",
            ProviderName = "Microsoft.EntityFrameworkCore.Sqlite",
            ForNativeAot = true
        };
        var secondFiles = generator.Select(secondOptions).GenerateModel(model, secondOptions);

        Assert.All(
            runtimeModel.GetUnsafeAccessors().Values,
            accessor => Assert.Equal("SecondNamespace", accessor.Namespace));
        Assert.Contains(
            "namespace SecondNamespace",
            secondFiles.Single(f => f.Path == "DbContextModel.cs").Code);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Compiled_model_keeps_the_semantics_of_an_enum_with_members_named_by_keywords(bool nativeAot)
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<KeywordEnumOwner>().Property(e => e.Kind).HasConversion(
            (v, context) => v.ToString(),
            (v, context) => Enum.Parse<KeywordEnum>(v),
            new ProviderValueSemantics(
                preservesEquality: true,
                preservesOrder: false,
                new ProviderValueMapFormat(
                    Enum.GetValues<KeywordEnum>().Select(v => new KeyValuePair<object, object>(v.ToString(), v)))));

        // The model is compiled, so a member written as KeywordEnum.class would not build.
        var compiledType = CompileModel(builder.FinalizeModel(designTime: true), nativeAot);
        var compiledModel = (IModel)compiledType.GetProperty("Instance")!.GetValue(null)!;

        using var runtimeServices = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider();
        runtimeServices.GetRequiredService<IModelRuntimeInitializer>().Initialize(compiledModel);
        var semantics = compiledModel.FindEntityType(typeof(KeywordEnumOwner))!.FindProperty(nameof(KeywordEnumOwner.Kind))!
            .GetTypeMapping().ProviderValueSemantics;

        var format = Assert.IsType<ProviderValueMapFormat>(Assert.IsType<ProviderValueSemantics>(semantics).Format);
        Assert.Contains(format.Entries, e => (string)e.Key == "class" && (KeywordEnum)e.Value == KeywordEnum.@class);
        Assert.Contains(format.Entries, e => (string)e.Key == "event" && (KeywordEnum)e.Value == KeywordEnum.@event);
    }

    // The map of an enum follows from the enum, which can have hundreds of members and be the type of many properties.
    [Theory, InlineData(false), InlineData(true)]
    public void Compiled_model_does_not_write_the_value_map_of_an_enum_stored_as_text(bool nativeAot)
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<KeywordEnumOwner>().Property(e => e.Kind).HasConversion(new EnumToStringConverter<KeywordEnum>());
        var model = builder.FinalizeModel(designTime: true);

        Assert.DoesNotContain(
            GenerateModel(model, nativeAot), f => f.Code.Contains(nameof(KeyValuePair<,>), StringComparison.Ordinal));

        var compiledModel = (IModel)CompileModel(model, nativeAot).GetProperty("Instance")!.GetValue(null)!;
        using var runtimeServices = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider();
        runtimeServices.GetRequiredService<IModelRuntimeInitializer>().Initialize(compiledModel);

        Assert.Same(
            EnumToStringConverter<KeywordEnum>.Instance.ProviderValueSemantics,
            compiledModel.FindEntityType(typeof(KeywordEnumOwner))!.FindProperty(nameof(KeywordEnumOwner.Kind))!.GetTypeMapping()
                .ProviderValueSemantics);
    }

    public static readonly TheoryData<object> MappedValues = new()
    {
        Guid.Parse("01020304-0506-0708-090a-0b0c0d0e0f10"),
        new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddTicks(7),
        new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.FromHours(2)),
        new DateOnly(2020, 1, 2),
        new TimeOnly(3, 4, 5),
        TimeSpan.FromTicks(1234567),
        12.50m,
        (byte)3,
        'x'
    };

    [Theory, MemberData(nameof(MappedValues))]
    public void Compiled_model_keeps_a_value_map_of_values(object value)
        => GetType().GetMethod(nameof(CompiledModelKeepsValueMap), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(value.GetType()).Invoke(null, BindingFlags.DoNotWrapExceptions, null, [value], null);

    private static void CompiledModelKeepsValueMap<T>(T value)
        where T : struct
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<MappedValueOwner<T>>(
            b =>
            {
                b.ToTable("Owners");
                b.Property(e => e.Value).HasConversion(
                    (v, context) => v.ToString()!,
                    (v, context) => default,
                    new ProviderValueSemantics(
                        preservesEquality: true,
                        preservesOrder: false,
                        new ProviderValueMapFormat([new KeyValuePair<object, object>("A", value)], otherValuesModelValue: value)));
            });

        var compiledType = CompileModel(builder.FinalizeModel(designTime: true), nativeAot: true);
        var compiledModel = (IModel)compiledType.GetProperty("Instance")!.GetValue(null)!;

        using var runtimeServices = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider();
        runtimeServices.GetRequiredService<IModelRuntimeInitializer>().Initialize(compiledModel);
        var format = Assert.IsType<ProviderValueMapFormat>(
            compiledModel.FindEntityType(typeof(MappedValueOwner<T>))!.FindProperty(nameof(MappedValueOwner<>.Value))!.GetTypeMapping()
                .ProviderValueSemantics!.Format);

        Assert.Equal(new KeyValuePair<object, object>("A", value), Assert.Single(format.Entries));
        Assert.Equal(value, Assert.IsType<T>(format.OtherValuesModelValue));

        // Neither the offset nor the kind takes part in equality.
        Assert.Equal(value.ToString(), format.OtherValuesModelValue.ToString());
        Assert.Equal((value as DateTime?)?.Kind, (format.OtherValuesModelValue as DateTime?)?.Kind);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Compiled_model_is_not_generated_when_a_value_map_has_a_model_value_that_cannot_be_written(bool nativeAot)
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<MoneyOwner>().Property(e => e.Price).HasConversion(CreateMoneyConverter());

        Assert.Equal(
            DesignStrings.CompiledModelProviderValueSemantics(
                nameof(MoneyOwner), nameof(MoneyOwner.Price), "ValueConverter<Money, string>"),
            Assert.Throws<InvalidOperationException>(() => CompileModel(builder.FinalizeModel(designTime: true), nativeAot)).Message);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Compiled_model_is_not_generated_when_a_value_map_of_an_element_cannot_be_written(bool nativeAot)
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<MoneyListOwner>().PrimitiveCollection(e => e.Prices).ElementType().HasConversion(CreateMoneyConverter());

        Assert.Equal(
            DesignStrings.CompiledModelProviderValueSemantics(
                nameof(MoneyListOwner), nameof(MoneyListOwner.Prices), "ValueConverter<Money, string>"),
            Assert.Throws<InvalidOperationException>(() => CompileModel(builder.FinalizeModel(designTime: true), nativeAot)).Message);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Compiled_model_keeps_a_value_map_that_cannot_be_written_when_the_converter_has_an_instance_property(bool nativeAot)
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<MoneyOwner>().Property(e => e.Price).HasConversion(MoneyConverter.Instance);

        var compiledType = CompileModel(builder.FinalizeModel(designTime: true), nativeAot);
        var compiledModel = (IModel)compiledType.GetProperty("Instance")!.GetValue(null)!;

        using var runtimeServices = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider();
        runtimeServices.GetRequiredService<IModelRuntimeInitializer>().Initialize(compiledModel);
        var mapping = compiledModel.FindEntityType(typeof(MoneyOwner))!.FindProperty(nameof(MoneyOwner.Price))!.GetTypeMapping();

        Assert.Same(MoneyConverter.Instance.ProviderValueSemantics, mapping.ProviderValueSemantics);
    }

    // A class instance is not a constant that generated code can write.
    private static ProviderValueSemantics CreateMoneySemantics()
        => new(
            preservesEquality: true,
            preservesOrder: false,
            new ProviderValueMapFormat([new KeyValuePair<object, object>("USD", Money.Usd)]));

    private static ValueConverter<Money, string> CreateMoneyConverter()
        => new((v, context) => v.Code, (v, context) => Money.Parse(v), null, CreateMoneySemantics());

    private static IReadOnlyCollection<ScaffoldedFile> GenerateModel(IModel model, bool nativeAot)
    {
        var options = new CompiledModelCodeGenerationOptions
        {
            ContextType = typeof(DbContext),
            ModelNamespace = "TestNamespace",
            ProviderName = "Microsoft.EntityFrameworkCore.Sqlite",
            ForNativeAot = nativeAot
        };

        using var designServices = (ServiceProvider)SqliteTestHelpers.Instance
            .CreateDesignServiceProvider("Microsoft.EntityFrameworkCore.Sqlite");
        return designServices.GetRequiredService<ICompiledModelCodeGeneratorSelector>()
            .Select(options)
            .GenerateModel(model, options);
    }

    private static Type CompileModel(IModel model, bool nativeAot)
    {
        var files = GenerateModel(model, nativeAot);

        var build = new BuildSource { Sources = files.ToDictionary(f => f.Path, f => f.Code) };
        build.References.Add(BuildReference.ByName("System.Text.Json"));
        build.References.Add(BuildReference.ByName("System.Threading.Thread"));
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore"));
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.Abstractions"));
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.Relational"));
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.Sqlite"));
        build.References.Add(BuildReference.ByName(typeof(CSharpRuntimeModelCodeGeneratorTest).Assembly.GetName().Name!));

        return build.BuildInMemory().GetType("TestNamespace.DbContextModel", throwOnError: true)!;
    }

    public sealed class CollectionOwner
    {
        public int Id { get; set; }
        public List<int> Values { get; set; } = [];
    }

    public enum KeywordEnum
    {
        @class = 1,
        @event = 2
    }

    public class MappedValueOwner<T>
        where T : struct
    {
        public int Id { get; set; }
        public T Value { get; set; }
    }

    public class KeywordEnumOwner
    {
        public int Id { get; set; }
        public KeywordEnum Kind { get; set; }
    }

    public sealed class Money
    {
        public static Money Usd { get; } = new("USD");
        public static Money Eur { get; } = new("EUR");

        private Money(string code)
            => Code = code;

        public string Code { get; }

        public static Money Parse(string code)
            => code == "USD" ? Usd : Eur;
    }

    public class MoneyOwner
    {
        public int Id { get; set; }
        public Money Price { get; set; } = null!;
    }

    public class MoneyListOwner
    {
        public int Id { get; set; }
        public List<Money> Prices { get; set; } = [];
    }

    public sealed class MoneyConverter() : ValueConverter<Money, string>(
        v => v.Code, v => Money.Parse(v), null, CreateMoneySemantics())
    {
        public static MoneyConverter Instance { get; } = new();
    }

    public class PrivateSetterEntity
    {
        public int Id { get; set; }
        public string Value { get; private set; } = null!;
    }

    public sealed class Int32AsStringReaderWriter : JsonValueReaderWriter<int>
    {
        public static Int32AsStringReaderWriter Instance { get; } = new();

        public override int FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => int.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture);

        public override void ToJsonTyped(Utf8JsonWriter writer, int value, DbContext? context = null)
            => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));

        public override Expression ConstructorExpression
            => Expression.Property(null, typeof(Int32AsStringReaderWriter), nameof(Instance));
    }

    public sealed class ConstructorOnlyReaderWriter : JsonValueReaderWriter<string>
    {
        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        public override Expression ConstructorExpression
            => Expression.New(typeof(ConstructorOnlyReaderWriter));
    }

    public sealed class SingletonReaderWriter : JsonValueReaderWriter<string>
    {
        private SingletonReaderWriter()
        {
        }

        public static SingletonReaderWriter Instance { get; } = new();

        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        public override Expression ConstructorExpression
            => Expression.Property(null, typeof(SingletonReaderWriter), nameof(Instance));
    }
}
