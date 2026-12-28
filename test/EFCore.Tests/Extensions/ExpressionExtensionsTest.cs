// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.ModelBuilding;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore;

public class ExpressionExtensionsTest
{
    [Fact]
    public void CreateEFPropertyExpression_does_not_add_complex_property_path_for_boxed_complex_type()
    {
        var modelBuilder = new ModelBuilder();
        modelBuilder.Entity<EntityWithBoxedComplexProperty>()
            .ComplexProperty(e => e.Id, b => b.Property(id => id.Value));

        var property = modelBuilder.FinalizeModel().FindEntityType(typeof(EntityWithBoxedComplexProperty))!
            .FindComplexProperty(nameof(EntityWithBoxedComplexProperty.Id))!
            .ComplexType.FindProperty(nameof(BoxedComplexPropertyId.Value))!;
        Expression<Func<EntityWithBoxedComplexProperty, object>> expression = e => e.Id;

        var propertyAccess = Assert.IsAssignableFrom<MethodCallExpression>(
            Infrastructure.ExpressionExtensions.CreateEFPropertyExpression(expression.Body, property));

        var target = propertyAccess.Arguments[0];
        while (target is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion)
        {
            target = conversion.Operand;
        }

        var memberAccess = Assert.IsAssignableFrom<MemberExpression>(target);
        Assert.Equal(nameof(EntityWithBoxedComplexProperty.Id), memberAccess.Member.Name);
        Assert.Equal(nameof(BoxedComplexPropertyId.Value), propertyAccess.Arguments[1].GetConstantValue<string>());
    }

    [Fact]
    public void CreateEFPropertyExpression_does_not_add_complex_property_path_for_complex_subtype_of_entity()
    {
        var modelBuilder = new ModelBuilder();
        modelBuilder.Entity<EntityWithDerivedComplexProperty>(b =>
        {
            b.HasKey(e => e.Key);
            b.ComplexProperty(e => e.Id, c =>
            {
                c.Property(i => i.Value);
                c.Ignore(i => i.Id);
            });
        });

        var property = modelBuilder.FinalizeModel().FindEntityType(typeof(EntityWithDerivedComplexProperty))!
            .FindComplexProperty(nameof(EntityWithDerivedComplexProperty.Id))!
            .ComplexType.FindProperty(nameof(DerivedComplexProperty.Value))!;
        Expression<Func<EntityWithDerivedComplexProperty, object>> expression = e => e.Id;

        var propertyAccess = Assert.IsAssignableFrom<MethodCallExpression>(
            Infrastructure.ExpressionExtensions.CreateEFPropertyExpression(expression.Body, property));

        var target = propertyAccess.Arguments[0];
        while (target is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion)
        {
            target = conversion.Operand;
        }

        var memberAccess = Assert.IsAssignableFrom<MemberExpression>(target);
        Assert.Equal(nameof(EntityWithDerivedComplexProperty.Id), memberAccess.Member.Name);
        Assert.Equal(nameof(DerivedComplexProperty.Value), propertyAccess.Arguments[1].GetConstantValue<string>());
    }

    private class EntityWithBoxedComplexProperty
    {
        public BoxedComplexPropertyId Id { get; set; }
    }

    private readonly record struct BoxedComplexPropertyId(int Value);

    private class EntityWithDerivedComplexProperty
    {
        public int Key { get; set; }
        public DerivedComplexProperty Id { get; set; } = null!;
    }

    private class DerivedComplexProperty : EntityWithDerivedComplexProperty
    {
        public int Value { get; set; }
    }

    [Fact]
    public void Get_property_access_should_return_property_info_when_valid_property_access_expression()
    {
        Expression<Func<DateTime, int>> expression = d => d.Hour;

        var propertyInfo = expression.GetPropertyAccess();

        Assert.NotNull(propertyInfo);
        Assert.Equal("Hour", propertyInfo.Name);
    }

    [Fact]
    public void Get_property_access_should_throw_when_not_property_access()
    {
        Expression<Func<DateTime, int>> expression = d => 123;

        Assert.Contains(
            CoreStrings.InvalidMemberExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetPropertyAccess()).Message);
    }

    [Fact]
    public void Get_property_access_should_throw_when_not_property_access_on_the_provided_argument()
    {
        var closure = DateTime.Now;
        Expression<Func<DateTime, int>> expression = d => closure.Hour;

        Assert.Contains(
            CoreStrings.InvalidMemberExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetPropertyAccess()).Message);
    }

    [Fact]
    public void Get_property_access_should_remove_convert()
    {
        Expression<Func<DateTime, long>> expression = d => d.Hour;

        var propertyInfo = expression.GetPropertyAccess();

        Assert.NotNull(propertyInfo);
        Assert.Equal("Hour", propertyInfo.Name);
    }

    [Fact]
    public void Get_property_access_list_should_return_property_info_collection()
    {
        Expression<Func<DateTime, object>> expression = d => new { d.Date, d.Day };

        var propertyInfos = expression.GetPropertyAccessList();

        Assert.NotNull(propertyInfos);
        Assert.Equal(2, propertyInfos.Count);
        Assert.Equal("Date", propertyInfos.First().Name);
        Assert.Equal("Day", propertyInfos.Last().Name);
    }

    [Fact]
    public void Get_property_access_should_handle_convert()
    {
        Expression<Func<DateTime, object>> expression = d => d.Date;

        var propertyInfos = expression.GetPropertyAccess();

        Assert.NotNull(propertyInfos);
    }

    [Fact]
    public void Get_property_access_list_should_handle_convert()
    {
        Expression<Func<DateTime, object>> expression = d => new { d.Date, d.Day };

        var propertyInfos = expression.GetPropertyAccessList();

        Assert.NotNull(propertyInfos);
        Assert.Equal(2, propertyInfos.Count);
        Assert.Equal("Date", propertyInfos.First().Name);
        Assert.Equal("Day", propertyInfos.Last().Name);
    }

    [Fact]
    public void Get_property_access_list_should_throw_when_invalid_expression()
    {
        Expression<Func<DateTime, object>> expression = d => new { P = d.AddTicks(23) };

        Assert.Contains(
            CoreStrings.InvalidMembersExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetPropertyAccessList()).Message);
    }

    [Fact]
    public void Get_property_access_list_should_throw_when_property_access_not_on_the_provided_argument()
    {
        var closure = DateTime.Now;

        Expression<Func<DateTime, object>> expression = d => new { d.Date, closure.Day };

        Assert.Contains(
            CoreStrings.InvalidMembersExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetPropertyAccessList()).Message);
    }

    [Fact]
    public void Get_member_access_should_return_property_info_when_valid_property_access_expression()
    {
        Expression<Func<DateTime, int>> propertyExpression = d => d.Hour;
        var memberInfo = propertyExpression.GetMemberAccess();

        Assert.NotNull(memberInfo);
        Assert.IsAssignableFrom<PropertyInfo>(memberInfo);
        Assert.Equal("Hour", memberInfo.Name);
    }

    [Fact]
    public void Get_member_access_should_return_field_info_when_valid_field_access_expression()
    {
        Expression<Func<ModelBuilderTest.EntityWithFields, int>> fieldExpression = e => e.CompanyId;
        var memberInfo = fieldExpression.GetMemberAccess();

        Assert.NotNull(memberInfo);
        Assert.IsAssignableFrom<FieldInfo>(memberInfo);
        Assert.Equal("CompanyId", memberInfo.Name);
    }

    [Fact]
    public void Get_member_access_should_throw_when_not_member_access()
    {
        Expression<Func<ModelBuilderTest.EntityWithFields, int>> expression = e => 123;

        Assert.Contains(
            CoreStrings.InvalidMemberExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetMemberAccess()).Message);
    }

    [Fact]
    public void Get_member_access_should_throw_when_not_member_access_on_the_provided_argument()
    {
        var closure = new ModelBuilderTest.EntityWithFields
        {
            Id = 1,
            CompanyId = 100,
            TenantId = 200
        };

        Expression<Func<ModelBuilderTest.EntityWithFields, int>> expression = e => closure.CompanyId;

        Assert.Contains(
            CoreStrings.InvalidMemberExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetMemberAccess()).Message);
    }

    [Fact]
    public void Get_member_access_should_handle_convert()
    {
        // Note: CompanyId is an int, so we are converting int -> long
        Expression<Func<ModelBuilderTest.EntityWithFields, long>> fieldExpression = e => e.CompanyId;

        var memberInfo = fieldExpression.GetMemberAccess();

        Assert.NotNull(memberInfo);
        Assert.Equal("CompanyId", memberInfo.Name);
    }

    [Fact]
    public void Get_member_access_list_should_handle_convert()
    {
        Expression<Func<ModelBuilderTest.EntityWithFields, object>> expression = e => new { e.Id, e.CompanyId };

        var memberInfos = expression.GetMemberAccessList();

        Assert.NotNull(memberInfos);
        Assert.Equal(2, memberInfos.Count);
        Assert.Equal("Id", memberInfos.First().Name);
        Assert.Equal("CompanyId", memberInfos.Last().Name);
    }

    [Fact]
    public void Get_member_access_list_should_throw_when_invalid_expression()
    {
        Expression<Func<ModelBuilderTest.EntityWithFields, object>> expression = e => new { P = e.Id + e.CompanyId };

        Assert.Contains(
            CoreStrings.InvalidMembersExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetMemberAccessList()).Message);
    }

    [Fact]
    public void Get_member_access_list_should_throw_when_member_access_not_on_the_provided_argument()
    {
        var closure = new ModelBuilderTest.EntityWithFields
        {
            Id = 1,
            CompanyId = 100,
            TenantId = 200
        };

        Expression<Func<ModelBuilderTest.EntityWithFields, object>> expression = e => new { e.Id, closure.CompanyId };

        Assert.Contains(
            CoreStrings.InvalidMembersExpression(expression),
            Assert.Throws<ArgumentException>(() => expression.GetMemberAccessList()).Message);
    }

    private sealed class ComplexBlog
    {
        public string Title { get; set; } = null!;
        public List<ComplexPost> Posts { get; } = [];
        public ComplexPost[] PostArray { get; } = [];
    }

    private sealed class ComplexPost
    {
        public string Title { get; set; } = null!;
        public List<ComplexComment> Comments { get; } = [];
    }

    private sealed class ComplexComment
    {
        public string Text { get; set; } = null!;
    }

    [Fact]
    public void MatchComplexMemberAccessList_handles_simple_member()
    {
        Expression<Func<ComplexBlog, object>> expression = b => b.Title;

        var (members, isCollection, collectionIndices) = expression.MatchComplexMemberAccessList(nameof(expression));

        var leaf = Assert.Single(members);
        Assert.Equal(["Title"], leaf.Select(m => m.Name));
        Assert.Null(isCollection);
        Assert.Null(collectionIndices);
    }

    [Fact]
    public void MatchComplexMemberAccessList_handles_select_over_complex_collection()
    {
        Expression<Func<ComplexBlog, object>> expression = b => b.Posts.Select(p => p.Title);

        var (members, isCollection, collectionIndices) = expression.MatchComplexMemberAccessList(nameof(expression));

        var leaf = Assert.Single(members);
        Assert.Equal(["Posts", "Title"], leaf.Select(m => m.Name));
        Assert.NotNull(isCollection);
        Assert.Equal([true, false], Assert.Single(isCollection));
        Assert.NotNull(collectionIndices);
        Assert.Equal([null], Assert.Single(collectionIndices));
    }

    [Fact]
    public void MatchComplexMemberAccessList_handles_nested_select()
    {
        Expression<Func<ComplexBlog, object>> expression =
            b => b.Posts.Select(p => p.Comments.Select(c => c.Text));

        var (members, isCollection, collectionIndices) = expression.MatchComplexMemberAccessList(nameof(expression));

        var leaf = Assert.Single(members);
        Assert.Equal(["Posts", "Comments", "Text"], leaf.Select(m => m.Name));
        Assert.NotNull(isCollection);
        Assert.Equal(new[] { true, true, false }, Assert.Single(isCollection));
        Assert.NotNull(collectionIndices);
        Assert.Equal(new int?[] { null, null }, Assert.Single(collectionIndices));
    }

    [Fact]
    public void MatchComplexMemberAccessList_handles_list_indexer()
    {
        Expression<Func<ComplexBlog, object>> expression = b => b.Posts[0].Title;

        var (members, isCollection, collectionIndices) = expression.MatchComplexMemberAccessList(nameof(expression));

        var leaf = Assert.Single(members);
        Assert.Equal(["Posts", "Title"], leaf.Select(m => m.Name));
        Assert.NotNull(isCollection);
        Assert.Equal([true, false], Assert.Single(isCollection));
        Assert.NotNull(collectionIndices);
        Assert.Equal(new int?[] { 0 }, Assert.Single(collectionIndices));
    }

    [Fact]
    public void MatchComplexMemberAccessList_handles_array_indexer()
    {
        Expression<Func<ComplexBlog, object>> expression = b => b.PostArray[2].Title;

        var (members, isCollection, collectionIndices) = expression.MatchComplexMemberAccessList(nameof(expression));

        var leaf = Assert.Single(members);
        Assert.Equal(["PostArray", "Title"], leaf.Select(m => m.Name));
        Assert.NotNull(isCollection);
        Assert.Equal([true, false], Assert.Single(isCollection));
        Assert.NotNull(collectionIndices);
        Assert.Equal(new int?[] { 2 }, Assert.Single(collectionIndices));
    }

    [Fact]
    public void MatchComplexMemberAccessList_handles_anonymous_with_mixed_leaves()
    {
        Expression<Func<ComplexBlog, object>> expression =
            b => new { b.Title, Names = b.Posts.Select(p => p.Title) };

        var (members, isCollection, collectionIndices) = expression.MatchComplexMemberAccessList(nameof(expression));

        Assert.Equal(2, members.Count);
        Assert.Equal(["Title"], members[0].Select(m => m.Name));
        Assert.Equal(["Posts", "Title"], members[1].Select(m => m.Name));
        Assert.NotNull(isCollection);
        Assert.Equal([false], isCollection[0]);
        Assert.Equal([true, false], isCollection[1]);
        Assert.NotNull(collectionIndices);
        Assert.Null(collectionIndices[0]);
        Assert.Equal([null], collectionIndices[1]);
    }

    [Fact]
    public void MatchComplexMemberAccessList_throws_for_non_constant_indexer()
    {
        var idx = 1;
        Expression<Func<ComplexBlog, object>> expression = b => b.Posts[idx].Title;

        Assert.Throws<ArgumentException>(() => expression.MatchComplexMemberAccessList(nameof(expression)));
    }

    [Fact]
    public void MatchComplexMemberAccessList_throws_for_unrelated_call()
    {
        Expression<Func<ComplexBlog, object>> expression = b => b.Posts.First().Title;

        Assert.Throws<ArgumentException>(() => expression.MatchComplexMemberAccessList(nameof(expression)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CreateEFPropertyExpression_preserves_access_from_a_complex_target(bool makeNullable, bool objectTarget)
    {
        var modelBuilder = new ModelBuilder();
        var entity = modelBuilder.Entity<PropertyExpressionEntity>();
        entity.ComplexProperty(e => e.Details, b => b.ComplexProperty(e => e.Nested, n => n.Property(e => e.Value)));
        var property = (IProperty)entity.Metadata.FindComplexProperty(nameof(PropertyExpressionEntity.Details))!.ComplexType
            .FindComplexProperty(nameof(PropertyExpressionDetails.Nested))!.ComplexType
            .FindProperty(nameof(PropertyExpressionNested.Value))!;
        var target = Expression.Parameter(objectTarget ? typeof(object) : typeof(PropertyExpressionNested), "nested");

        var expected = target.CreateEFPropertyExpression((IPropertyBase)property, makeNullable);
        var actual = target.CreateEFPropertyExpression(property, makeNullable);

        Assert.True(ExpressionEqualityComparer.Instance.Equals(expected, actual));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Entity_rooted_property_access_preserves_complex_path_when_clr_types_match(bool predicate)
    {
        var modelBuilder = new ModelBuilder();
        var entity = modelBuilder.Entity<PropertyExpressionEntityWithSameClrType>();
        entity.Property(e => e.Id);
        entity.ComplexProperty(e => e.Link, b => b.Property(e => e.Id));
        var property = (IProperty)entity.Metadata.FindComplexProperty(nameof(PropertyExpressionEntityWithSameClrType.Link))!.ComplexType
            .FindProperty(nameof(PropertyExpressionEntityWithSameClrType.Id))!;
        Expression<Func<PropertyExpressionEntityWithSameClrType, int>> expected = e
            => EF.Property<int>(
                EF.Property<PropertyExpressionEntityWithSameClrType>(e, nameof(PropertyExpressionEntityWithSameClrType.Link)),
                nameof(PropertyExpressionEntityWithSameClrType.Id));

        var actual = predicate
            ? Assert.IsAssignableFrom<BinaryExpression>(
                Internal.ExpressionExtensions.BuildPredicate([property], new ValueBuffer([11]), expected.Parameters[0])).Left
            : expected.Parameters[0].CreateKeyValuesExpression([property]);

        Assert.True(ExpressionEqualityComparer.Instance.Equals(expected.Body, actual));
    }

    [Fact]
    public void CreateEFPropertyExpression_traverses_nested_complex_properties_from_an_entity_target()
    {
        var modelBuilder = new ModelBuilder();
        var entity = modelBuilder.Entity<PropertyExpressionEntity>();
        entity.ComplexProperty(e => e.Details, b => b.ComplexProperty(e => e.Nested, n => n.Property(e => e.Value)));
        var property = (IReadOnlyProperty)entity.Metadata.FindComplexProperty(nameof(PropertyExpressionEntity.Details))!.ComplexType
            .FindComplexProperty(nameof(PropertyExpressionDetails.Nested))!.ComplexType
            .FindProperty(nameof(PropertyExpressionNested.Value))!;
        Expression<Func<PropertyExpressionEntity, int>> expected = e
            => EF.Property<int>(
                EF.Property<PropertyExpressionNested>(
                    EF.Property<PropertyExpressionDetails>(e, nameof(PropertyExpressionEntity.Details)),
                    nameof(PropertyExpressionDetails.Nested)),
                nameof(PropertyExpressionNested.Value));

        var actual = expected.Parameters[0].CreateEFPropertyExpression(property, makeNullable: false);

        Assert.True(ExpressionEqualityComparer.Instance.Equals(expected.Body, actual));
        Assert.True(
            ExpressionEqualityComparer.Instance.Equals(
                expected.Body,
                expected.Parameters[0].CreateKeyValuesExpression([(IProperty)property])));
    }

    private class PropertyExpressionEntity
    {
        public int Id { get; set; }
        public PropertyExpressionDetails Details { get; set; } = null!;
    }

    private class PropertyExpressionDetails
    {
        public PropertyExpressionNested Nested { get; set; } = null!;
    }

    private class PropertyExpressionNested
    {
        public int Value { get; set; }
    }

    private class PropertyExpressionEntityWithSameClrType
    {
        public int Id { get; set; }
        public PropertyExpressionEntityWithSameClrType Link { get; set; } = null!;
    }
}
