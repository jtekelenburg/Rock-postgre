using System;

namespace Rock.Data.Database.PostgreSql
{
    internal static class PostgreSqlSchemaTypeMapper
    {
        internal static string Map(Type clrType, int? maxLength = null, int? precision = null, int? scale = null)
        {
            if (clrType == null) throw new ArgumentNullException(nameof(clrType));
            clrType = Nullable.GetUnderlyingType(clrType) ?? clrType;
            if (clrType.IsEnum) clrType = Enum.GetUnderlyingType(clrType);
            if (clrType == typeof(string))
            {
                // EF6 SQL Server nvarchar(max) may expose its provider maximum as a finite facet.
                if (!maxLength.HasValue || maxLength == -1 || maxLength == 1073741823 || maxLength == int.MaxValue) return "text";
                if (maxLength <= 0) throw new ArgumentOutOfRangeException(nameof(maxLength));
                if (maxLength > 10485760) throw new NotSupportedException("String length exceeds PostgreSQL varchar limit; review required.");
                return $"varchar({maxLength.Value})";
            }
            if (clrType == typeof(decimal))
            {
                if (!precision.HasValue && !scale.HasValue) return "numeric";
                if (!precision.HasValue || !scale.HasValue || precision < 1 || precision > 1000 || scale < 0 || scale > precision)
                    throw new ArgumentException("Invalid numeric precision or scale.");
                return $"numeric({precision.Value},{scale.Value})";
            }
            if (clrType == typeof(int)) return "integer";
            if (clrType == typeof(long)) return "bigint";
            if (clrType == typeof(short) || clrType == typeof(byte)) return "smallint";
            if (clrType == typeof(bool)) return "boolean";
            if (clrType == typeof(Guid)) return "uuid";
            if (clrType == typeof(byte[])) return "bytea";
            if (clrType == typeof(DateTime)) return "timestamp without time zone";
            if (clrType == typeof(DateTimeOffset)) return "timestamp with time zone";
            if (clrType == typeof(TimeSpan)) return "interval";
            if (clrType == typeof(float)) return "real";
            if (clrType == typeof(double)) return "double precision";
            throw new NotSupportedException("Unsupported CLR schema type: " + clrType.FullName);
        }
    }
}
