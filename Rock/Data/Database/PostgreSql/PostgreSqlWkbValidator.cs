using System;

namespace Rock.Data.Database.PostgreSql
{
    internal static class PostgreSqlWkbValidator
    {
        internal static void Validate(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            int offset = 0;
            ReadGeometry(bytes, ref offset, 0, 0);
            if (offset != bytes.Length) throw new FormatException("Trailing WKB data.");
        }

        private static uint ReadUInt(byte[] b, ref int p, bool little)
        {
            if (b.Length - p < 4) throw new FormatException("Truncated WKB.");
            uint n = 0;
            for (int i = 0; i < 4; i++)
                n |= (uint)b[p + i] << (8 * (little ? i : 3 - i));
            p += 4;
            return n;
        }

        private static void Coordinates(byte[] b, ref int p, uint count, int dimensions)
        {
            long size = (long)count * dimensions * 8;
            if (size > b.Length - p) throw new FormatException("Truncated coordinates.");
            p += (int)size;
        }

        private static void ReadGeometry(byte[] b, ref int p, int depth, uint expected)
        {
            if (depth > 64 || p >= b.Length || b[p] > 1)
                throw new FormatException("Invalid WKB nesting or byte order.");
            bool little = b[p++] == 1;
            uint raw = ReadUInt(b, ref p, little);
            uint dimensionCode = raw / 1000;
            uint type = raw % 1000;
            if (dimensionCode > 3 || type < 1 || type > 7 || (expected != 0 && expected != type))
                throw new FormatException("Unsupported WKB geometry type.");
            int dimensions = dimensionCode == 0 ? 2 : dimensionCode == 3 ? 4 : 3;
            if (type == 1) { Coordinates(b, ref p, 1, dimensions); return; }
            uint count = ReadUInt(b, ref p, little);
            if (type == 2) { Coordinates(b, ref p, count, dimensions); return; }
            if (count > (uint)((b.Length - p) / 4)) throw new FormatException("Invalid WKB element count.");
            for (uint i = 0; i < count; i++)
            {
                if (type == 3) Coordinates(b, ref p, ReadUInt(b, ref p, little), dimensions);
                else ReadGeometry(b, ref p, depth + 1, type == 7 ? 0 : type - 3);
            }
        }
    }
}
