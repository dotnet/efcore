// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.BasicTypesModel;

namespace Microsoft.EntityFrameworkCore.Query.Translations;

public abstract class StringTranslationsRelationalTestBase<TFixture>(TFixture fixture) : StringTranslationsTestBase<TFixture>(fixture)
    where TFixture : BasicTypesQueryFixtureBase, new()
{
    #region Case sensitivity

    // All the following tests specify case sensitivity (via StringComparison), which isn't supported in relational databases, where the
    // column collation is used to control comparison semantics.

    public override Task Equals_with_OrdinalIgnoreCase()
        => AssertTranslationFailed(base.Equals_with_OrdinalIgnoreCase);

    public override Task Equals_with_Ordinal()
        => AssertTranslationFailed(base.Equals_with_OrdinalIgnoreCase);

    public override Task Static_Equals_with_OrdinalIgnoreCase()
        => AssertTranslationFailed(base.Static_Equals_with_OrdinalIgnoreCase);

    public override Task Static_Equals_with_Ordinal()
        => AssertTranslationFailed(base.Static_Equals_with_Ordinal);

    public override Task StartsWith_with_StringComparison_Ordinal()
        => AssertTranslationFailed(base.StartsWith_with_StringComparison_Ordinal);

    public override Task StartsWith_with_StringComparison_OrdinalIgnoreCase()
        => AssertTranslationFailed(base.StartsWith_with_StringComparison_OrdinalIgnoreCase);

    public override Task EndsWith_with_StringComparison_Ordinal()
        => AssertTranslationFailed(base.EndsWith_with_StringComparison_Ordinal);

    public override Task EndsWith_with_StringComparison_OrdinalIgnoreCase()
        => AssertTranslationFailed(base.EndsWith_with_StringComparison_OrdinalIgnoreCase);

    public override Task Contains_with_StringComparison_Ordinal()
        => AssertTranslationFailed(base.Contains_with_StringComparison_Ordinal);

    public override Task Contains_with_StringComparison_OrdinalIgnoreCase()
        => AssertTranslationFailed(base.Contains_with_StringComparison_OrdinalIgnoreCase);

    #endregion Case sensitivity

    #region Like

    [Fact] // #26661, precedence/parentheses - belongs in OperatorsQueryTestBase
    public virtual Task Where_Like_and_comparison()
        => AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Where(c => EF.Functions.Like(c.String, "S%") && c.Int == 8),
            ss => ss.Set<BasicTypesEntity>().Where(c => c.String.StartsWith("S") && c.Int == 8));

    [Fact] // #26661, precedence/parentheses - belongs in OperatorsQueryTestBase
    public virtual Task Where_Like_or_comparison()
        => AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Where(c => EF.Functions.Like(c.String, "S%") || c.Int == int.MaxValue),
            ss => ss.Set<BasicTypesEntity>().Where(c => c.String.StartsWith("S") || c.Id == int.MaxValue));

    [Fact]
    public virtual Task Like_with_non_string_column_using_ToString()
        => AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Where(o => EF.Functions.Like(o.Int.ToString(), "%5%")),
            ss => ss.Set<BasicTypesEntity>().Where(o => o.Int.ToString().Contains("5")));

    [Fact]
    public virtual Task Like_with_non_string_column_using_double_cast()
        => AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Where(o => EF.Functions.Like((string)(object)o.Int, "%5%")),
            ss => ss.Set<BasicTypesEntity>().Where(o => o.Int.ToString().Contains("5")));

    #endregion Like

    #region IndexOf

    [Fact]
    public virtual Task IndexOf_with_non_string_column_using_double_cast()
    {
        var pattern = "5";
        return AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Where(b => ((string)(object)b.Int).IndexOf(pattern) != -1),
            ss => ss.Set<BasicTypesEntity>().Where(b => b.Int.ToString().Contains(pattern)));
    }

    #endregion IndexOf

    #region Replace

    [Fact]
    public virtual Task Replace_with_non_string_column_using_double_cast()
        => AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Where(b => ((string)(object)b.Int).Replace("8", "3") == "3"),
            ss => ss.Set<BasicTypesEntity>().Where(b => b.Int.ToString().Replace("8", "3") == "3"));

    #endregion Replace

    #region Constant string instance with char column

    [Fact] // #39955
    public virtual async Task Contains_with_constant_instance_and_char_column()
    {
        await using var context = await CreateCharContext();

        var result = await context.Set<CharEntity>().Where(e => "aZ".Contains(e.Char)).Select(e => e.Id).ToListAsync();

        Assert.Equal(new[] { 1, 2 }, result.Order());
    }

    [Fact] // #39955
    public virtual async Task Contains_with_parameter_instance_and_char_column()
    {
        await using var context = await CreateCharContext();

        var value = "aZ";
        var result = await context.Set<CharEntity>().Where(e => value.Contains(e.Char)).Select(e => e.Id).ToListAsync();

        Assert.Equal(new[] { 1, 2 }, result.Order());
    }

    [Fact] // #39955
    public virtual async Task IndexOf_with_constant_instance_and_char_column()
    {
        await using var context = await CreateCharContext();

        var result = await context.Set<CharEntity>().Where(e => "aZ".IndexOf(e.Char) == 1).Select(e => e.Id).ToListAsync();

        Assert.Equal(new[] { 2 }, result);
    }

    [Fact] // #39955
    public virtual async Task StartsWith_with_constant_instance_and_char_column()
    {
        await using var context = await CreateCharContext();

        var result = await context.Set<CharEntity>().Where(e => "aZ".StartsWith(e.Char)).Select(e => e.Id).ToListAsync();

        Assert.Equal(new[] { 1 }, result);
    }

    [Fact] // #39955
    public virtual async Task EndsWith_with_constant_instance_and_char_column()
    {
        await using var context = await CreateCharContext();

        var result = await context.Set<CharEntity>().Where(e => "aZ".EndsWith(e.Char)).Select(e => e.Id).ToListAsync();

        Assert.Equal(new[] { 2 }, result);
    }

    private async Task<CharContext> CreateCharContext()
    {
        var contextFactory = await InitializeNonSharedTest<CharContext>(
            seed: context =>
            {
                context.AddRange(
                    new CharEntity { Id = 1, Char = 'a' },
                    new CharEntity { Id = 2, Char = 'Z' },
                    new CharEntity { Id = 3, Char = 'b' });
                return context.SaveChangesAsync();
            });

        return contextFactory.CreateDbContext();
    }

    protected class CharContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<CharEntity>().Property(e => e.Id).ValueGeneratedNever();
    }

    protected class CharEntity
    {
        public int Id { get; set; }
        public char Char { get; set; }
    }

    #endregion Constant string instance with char column
}
