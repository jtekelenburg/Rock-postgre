using System;
using System.Collections.Generic;
using System.Globalization;

namespace Rock.Data.Database.PostgreSql
{
    internal static class PostgreSqlSpatialTypeMapper
    {
        private static readonly HashSet<string> Subtypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Geometry", "Point", "LineString", "Polygon", "MultiPoint",
            "MultiLineString", "MultiPolygon", "GeometryCollection"
        };

        internal static string Geography(string subtype, int srid)
        {
            if (string.IsNullOrWhiteSpace(subtype) || !Subtypes.Contains(subtype))
                throw new ArgumentException("A supported reviewed spatial subtype is required.", nameof(subtype));
            if (srid <= 0 || srid > 998999)
                throw new ArgumentOutOfRangeException(nameof(srid));
            // The target database must independently verify that this SRID is geographic.
            return "geography(" + subtype.ToUpperInvariant() + "," +
                srid.ToString(CultureInfo.InvariantCulture) + ")";
        }
    }
}
