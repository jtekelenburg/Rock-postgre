using System;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlSpatialValue
    {
        private readonly byte[] _wkb;
        internal int Srid { get; }
        internal bool IsGeography { get; }

        internal PostgreSqlSpatialValue(byte[] wkb, int srid, bool isGeography)
        {
            if (wkb == null) throw new ArgumentNullException(nameof(wkb));
            if (wkb.Length < 5 || (wkb[0] != 0 && wkb[0] != 1))
                throw new ArgumentException("Invalid WKB header.", nameof(wkb));
            if (srid < 0 || srid > 998999 || (isGeography && srid == 0))
                throw new ArgumentOutOfRangeException(nameof(srid));
            _wkb = (byte[])wkb.Clone();
            PostgreSqlWkbValidator.Validate(_wkb, srid);
            Srid = srid;
            IsGeography = isGeography;
        }

        internal byte[] GetWkb() => (byte[])_wkb.Clone();
    }
}
