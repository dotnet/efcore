// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.SqlExpressions;

public class SqlConstantExpressionTest
{
    [Fact]
    public void JSON_path_quotation_uses_a_public_array_type()
    {
        IReadOnlyList<PathSegment> path = [new("Data"), new(new SqlConstantExpression(2, null)), new("a'b")];
        var constant = new SqlConstantExpression(path, path.GetType(), sensitive: true, RelationalTypeMapping.NullMapping);
        var reconstructed = Expression.Lambda<Func<SqlConstantExpression>>(constant.Quote()).Compile(preferInterpretation: true)();

        Assert.Equal(typeof(PathSegment[]), reconstructed.Type);
        Assert.Equal(path, Assert.IsType<PathSegment[]>(reconstructed.Value));
        Assert.True(reconstructed.IsSensitive);
        Assert.Same(RelationalTypeMapping.NullMapping, reconstructed.TypeMapping);
    }

    [Fact]
    public void Equals_of_IList_uses_deep_equality()
    {
        int[] x = [1, 2, 3];

        var a = new SqlConstantExpression(new[] { x.ToList() }, null);
        var b = new SqlConstantExpression(new[] { x.ToList() }, null);

        Assert.True(a.Equals(b));
    }

    [Fact]
    public void GetHashCode_of_IList_is_consistent_with_Equals()
    {
        int[] x = [1, 2, 3];

        var a = new SqlConstantExpression(x.ToList(), null);
        var b = new SqlConstantExpression(x.ToList(), null);

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }
}
