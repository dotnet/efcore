// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data.SqlTypes;
using System.Linq.Expressions;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;

public class SqlServerGeometryTypeMappingTests
{
    [Fact]
    public void GenerateSqlLiteral_works()
    {
        Assert.Equal("geometry::Parse('POINT (1 2)')", Literal(new Point(1, 2), "geometry"));
        Assert.Equal("geometry::STGeomFromText('POINT (1 2)', 4326)", Literal(new Point(1, 2) { SRID = 4326 }, "geometry"));
        Assert.Equal("geography::Parse('POINT (1 2)')", Literal(new Point(1, 2) { SRID = 4326 }, "geography"));
        Assert.Equal("geography::STGeomFromText('POINT (1 2)', 0)", Literal(new Point(1, 2), "geography"));
        Assert.Equal("geometry::Parse('POINT (1 2 3)')", Literal(new Point(1, 2, 3), "geometry"));
        Assert.Equal("geometry::Parse('POINT (1 2 3 4)')", Literal(new Point(new CoordinateZM(1, 2, 3, 4)), "geometry"));
        Assert.Equal("geometry::Parse('POINT (1 2 NULL 3)')", Literal(new Point(new CoordinateM(1, 2, 3)), "geometry"));
    }

    [Fact]
    public void CustomizeDataReaderExpression_converts_spatial_values()
    {
        var expected = new Point(1, 2);
        var parameter = Expression.Parameter(typeof(SqlBytes));
        var mapping = new SqlServerGeometryTypeMapping<Geometry>(NtsGeometryServices.Instance, "geometry");
        var expression = mapping.CustomizeDataReaderExpression(parameter);
        var converter = Expression.Lambda<Func<SqlBytes, Geometry>>(expression, parameter).Compile();
        var providerValue = new SqlBytes(new SqlServerBytesWriter { IsGeography = false }.Write(expected));

        Assert.True(expected.EqualsExact(converter(providerValue)));
    }

    private static string Literal(Geometry value, string storeType)
        => new SqlServerGeometryTypeMapping<Geometry>(NtsGeometryServices.Instance, storeType)
            .GenerateSqlLiteral(value);
}
