using System;
using System.Collections.Generic;
using System.Data.Entity.Migrations.Model;
using System.Text;

namespace Rock.Data.Database.PostgreSql
{
    internal static class PostgreSqlMigrationOperationValidator
    {
        private static readonly HashSet<string> SqlServerTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "nvarchar", "nchar", "ntext", "uniqueidentifier", "datetime", "datetime2",
            "smalldatetime", "datetimeoffset", "varbinary", "binary", "image", "tinyint",
            "money", "smallmoney", "rowversion", "sql_variant", "geography", "geometry", "hierarchyid"
        };

        internal static void Validate(IEnumerable<MigrationOperation> operations)
        {
            if (operations == null) throw new ArgumentNullException(nameof(operations));
            foreach (var operation in operations)
            {
                if (operation == null) throw new ArgumentException("Null migration operation.");
                if (operation is SqlOperation)
                    throw new NotSupportedException("Raw SQL requires explicit PostgreSQL review.");
                if (operation is CreateTableOperation table)
                    foreach (var column in table.Columns) ValidateColumn(column);
                if (operation is AddColumnOperation add) ValidateColumn(add.Column);
                if (operation is AlterColumnOperation alter) ValidateColumn(alter.Column);
                if (operation is CreateIndexOperation index && !string.IsNullOrEmpty(index.Name))
                    ValidateIdentifier(index.Name);
                if (operation is DropIndexOperation drop && !string.IsNullOrEmpty(drop.Name))
                    ValidateIdentifier(drop.Name);
            }
        }

        private static void ValidateColumn(ColumnModel column)
        {
            ValidateIdentifier(column.Name);
            if (!string.IsNullOrWhiteSpace(column.StoreType) && SqlServerTypes.Contains(column.StoreType.Trim()))
                throw new NotSupportedException("SQL Server store type requires explicit conversion: " + column.StoreType);
            if (!string.IsNullOrWhiteSpace(column.DefaultValueSql))
                throw new NotSupportedException("SQL default requires explicit PostgreSQL review: " + column.Name);
        }

        private static void ValidateIdentifier(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOf('\0') >= 0 || Encoding.UTF8.GetByteCount(name) > 63)
                throw new ArgumentException("Invalid PostgreSQL identifier: " + name);
        }
    }
}
