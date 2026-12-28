// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

public abstract class DbFunctionTypeMappingQueryTestBase<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : DbFunctionTypeMappingQueryTestBase<TFixture>.DbFunctionTypeMappingQueryFixtureBase, new()
{
    protected TFixture Fixture { get; } = fixture;

    protected PoolableDbContext CreateContext()
        => Fixture.CreateContext();

    [Fact]
    public virtual async Task Column_is_passed_as_stored()
    {
        using var context = CreateContext();

        Assert.Equal(
            ["GREEN", "RED"],
            await context.Set<Item>().OrderBy(e => e.Id).Select(e => Functions.UpperMapped(e.Color)).ToListAsync());
    }

    [Fact]
    public virtual async Task Parameter_has_the_type_mapping_of_the_function_parameter()
    {
        using var context = CreateContext();
        var color = Color.Green;

        Assert.Equal(
            [1],
            await context.Set<Item>().Where(e => Functions.UpperMapped(e.Color) == Functions.UpperMapped(color))
                .Select(e => e.Id).ToListAsync());
    }

    [Fact]
    public virtual async Task Constant_has_the_type_mapping_of_the_function_parameter()
    {
        using var context = CreateContext();

        Assert.Equal(
            [1],
            await context.Set<Item>().Where(e => Functions.UpperMapped(e.Color) == Functions.UpperMapped(Color.Green))
                .Select(e => e.Id).ToListAsync());
    }

    [Fact]
    public virtual async Task Parameter_of_function_with_translation_has_the_type_mapping_of_the_function_parameter()
    {
        using var context = CreateContext();
        var color = Color.Green;

        Assert.Equal(
            [1],
            await context.Set<Item>()
                .Where(e => Functions.UpperMapped(e.Color) == Functions.UpperMappedWithTranslation(color))
                .Select(e => e.Id).ToListAsync());
    }

    // Nothing says that the function takes text, so the value is sent as it is by default.
    [Fact]
    public virtual async Task Parameter_of_unconfigured_function_has_the_default_type_mapping()
    {
        using var context = CreateContext();
        var color = Color.Green;

        Assert.Equal(
            [2],
            await context.Set<Item>().Where(e => e.Id == Functions.Abs(color) + 1).Select(e => e.Id).ToListAsync());
    }

    // The function takes any type, so its store type does not say how a value of another type is sent.
    [Fact]
    public virtual async Task Parameter_of_another_type_than_the_type_mapping_has_the_default_type_mapping()
    {
        using var context = CreateContext();
        var number = 2;

        Assert.Equal(
            [2],
            await context.Set<Item>().Where(e => Functions.UpperObject(number) == "2" && e.Id == number)
                .Select(e => e.Id).ToListAsync());
    }

    public enum Color
    {
        Red,
        Green,
        Blue
    }

    public class Item
    {
        public int Id { get; set; }
        public Color Color { get; set; }
    }

    public static class Functions
    {
        public static string UpperMapped(Color color)
            => throw new NotSupportedException();

        public static string UpperMappedWithTranslation(Color color)
            => throw new NotSupportedException();

        public static string UpperObject(object value)
            => throw new NotSupportedException();

        public static int Abs(Color color)
            => throw new NotSupportedException();
    }

    public abstract class DbFunctionTypeMappingQueryFixtureBase : SharedStoreFixtureBase<PoolableDbContext>
    {
        protected override string StoreName
            => "DbFunctionTypeMappingQueryTest";

        protected abstract string TextStoreType { get; }

        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            modelBuilder.Entity<Item>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Color).HasConversion<string>().HasColumnType(TextStoreType);
                });

            var colorMapping = (RelationalTypeMapping)new StringTypeMapping(TextStoreType, DbType.String)
                .WithComposedConverter(new EnumToStringConverter<Color>());

            HasFunction(modelBuilder, nameof(Functions.UpperMapped), "UPPER").HasParameter("color").Metadata.TypeMapping = colorMapping;
            HasFunction(modelBuilder, nameof(Functions.UpperObject), "UPPER").HasParameter("value").HasStoreType(TextStoreType);
            HasFunction(modelBuilder, nameof(Functions.Abs), "ABS");

            modelBuilder.HasDbFunction(typeof(Functions).GetMethod(nameof(Functions.UpperMappedWithTranslation))!)
                .HasTranslation(
                    arguments => new SqlFunctionExpression(
                        "UPPER", arguments, nullable: true, argumentsPropagateNullability: [true], typeof(string), typeMapping: null))
                .HasParameter("color").Metadata.TypeMapping = colorMapping;
        }

        protected static DbFunctionBuilder HasFunction(ModelBuilder modelBuilder, string method, string name)
            => modelBuilder.HasDbFunction(typeof(Functions).GetMethod(method)!).HasName(name).IsBuiltIn();

        protected override Task SeedAsync(PoolableDbContext context)
        {
            context.AddRange(new Item { Id = 1, Color = Color.Green }, new Item { Id = 2, Color = Color.Red });

            return context.SaveChangesAsync();
        }
    }
}
