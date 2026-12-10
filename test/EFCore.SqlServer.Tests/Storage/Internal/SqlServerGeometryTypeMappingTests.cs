// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using System.Data.SqlTypes;
using System.Linq.Expressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage.Internal;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;

public class SqlServerGeometryTypeMappingTests
{
    [Fact]
    public void Parameter_and_literal_use_context_for_configured_converter()
    {
        using var command = new SqlCommand();
        using var context = new GeometryContext(10);
        var converter = new ValueConverter<Point, Geometry>(
            (point, dbContext) => new Point(point.X + (dbContext == null ? 0 : ((GeometryContext)dbContext).Offset), point.Y),
            (geometry, _) => (Point)geometry);
        var mapping = (ContextGeometryTypeMapping)new ContextGeometryTypeMapping()
            .WithComposedConverter(converter);
        var value = new Point(1, 2);
        IRelationalParameter relationalParameter = new TypeMappedRelationalParameter("value", "@value", mapping, nullable: false);
        var values = new Dictionary<string, object?> { ["value"] = value };

        relationalParameter.AddDbParameter(command, values, context);

        var parameter = Assert.Single(command.Parameters.Cast<SqlParameter>());
        Assert.Equal(SqlDbType.Udt, parameter.SqlDbType);
        Assert.Equal("geometry", parameter.UdtTypeName);
        var bytes = Assert.IsType<SqlBytes>(parameter.Value);
        var reader = new SqlServerBytesReader(NtsGeometryServices.Instance) { IsGeography = false };
        Assert.True(new Point(11, 2).EqualsExact(reader.Read(bytes.Value)));
        Assert.Equal("geometry::Parse('POINT (11 2)')", mapping.GenerateSqlLiteral(value, context));

        command.Parameters.Clear();
        relationalParameter.AddDbParameter(command, values);

        bytes = Assert.IsType<SqlBytes>(Assert.Single(command.Parameters.Cast<SqlParameter>()).Value);
        Assert.True(value.EqualsExact(reader.Read(bytes.Value)));
        Assert.Equal("geometry::Parse('POINT (1 2)')", mapping.GenerateSqlLiteral(value));
        Assert.Equal(0, mapping.CloneCount);
    }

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

    private class GeometryContext(int offset) : DbContext
    {
        public int Offset { get; } = offset;
    }

    private class ContextGeometryTypeMapping : SqlServerGeometryTypeMapping<Geometry>
    {
        public ContextGeometryTypeMapping()
            : base(NtsGeometryServices.Instance, "geometry")
        {
        }

        private ContextGeometryTypeMapping(
            RelationalTypeMappingParameters parameters, ValueConverter<Geometry, SqlBytes>? converter)
            : base(parameters, converter)
        {
        }

        public int CloneCount { get; private set; }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        {
            CloneCount++;
            return new ContextGeometryTypeMapping(parameters, SpatialConverter);
        }
    }
}
