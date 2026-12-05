// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

public class RelationalExpressionEqualityTest
{
    [Fact]
    public void JsonScalarExpression_GetHashCode_is_consistent_with_Equals()
    {
        var a = CreateJsonScalarExpression();
        var b = CreateJsonScalarExpression();

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        static JsonScalarExpression CreateJsonScalarExpression()
            => new(
                new ColumnExpression("Json", "b", typeof(string), typeMapping: null, nullable: false),
                [new PathSegment("Details"), new PathSegment(new SqlConstantExpression(1, typeMapping: null)), new PathSegment("Name")],
                typeof(string),
                typeMapping: null,
                nullable: true);
    }

    [Fact]
    public void JsonQueryExpression_GetHashCode_is_consistent_with_Equals()
    {
        var entityType = CreateModel().FindEntityType(typeof(Blog))!;

        var a = CreateJsonQueryExpression();
        var b = CreateJsonQueryExpression();

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        JsonQueryExpression CreateJsonQueryExpression()
            => new(
                entityType,
                new ColumnExpression("Json", "b", typeof(string), typeMapping: null, nullable: false),
                keyPropertyMap: null,
                [new PathSegment("Details"), new PathSegment("Name")],
                typeof(Blog),
                collection: false,
                nullable: false);
    }

    [Fact]
    public void FromSqlExpression_GetHashCode_is_consistent_with_Equals()
    {
        var a = CreateFromSqlExpression();
        var b = CreateFromSqlExpression();

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        static FromSqlExpression CreateFromSqlExpression()
            => new("b", "SELECT * FROM Blogs WHERE Id = {0}", Expression.Constant(new object[] { 1 }));
    }

    [Fact]
    public void EnumerableExpression_GetHashCode_is_consistent_with_Equals()
    {
        var a = new EnumerableExpression(Expression.Constant(1));
        var b = new EnumerableExpression(Expression.Constant(1));

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void TableValuedFunctionQueryRootExpression_GetHashCode_is_consistent_with_Equals()
    {
        var model = CreateModel();
        var entityType = model.FindEntityType(typeof(Blog))!;
        var function = model.GetRelationalModel().Functions.Single();

        var a = new TableValuedFunctionQueryRootExpression(entityType, function, [Expression.Constant(1)]);
        var b = new TableValuedFunctionQueryRootExpression(entityType, function, [Expression.Constant(1)]);

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    private static IModel CreateModel()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Blog>();
        modelBuilder.HasDbFunction(
            typeof(RelationalExpressionEqualityTest).GetMethod(nameof(GetBlogs), BindingFlags.NonPublic | BindingFlags.Static)!);

        return modelBuilder.FinalizeModel(designTime: true);
    }

    private static IQueryable<Blog> GetBlogs(int id)
        => throw new NotImplementedException();

    private class Blog
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }
}
