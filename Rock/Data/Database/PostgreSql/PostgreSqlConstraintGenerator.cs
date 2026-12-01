using System;
using System.Collections.Generic;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    internal enum PostgreSqlDeleteAction { NoAction, Restrict, Cascade, SetNull, SetDefault }

    internal sealed class PostgreSqlConstraintGenerator
    {
        private readonly PostgreSqlDatabaseDialect _dialect = new PostgreSqlDatabaseDialect();
        private string Q(string name) => _dialect.QuoteIdentifier(name);
        private string Table(string schema, string name) => Q(schema) + "." + Q(name);
        private string Columns(IEnumerable<string> columns)
        {
            if (columns == null) throw new ArgumentNullException(nameof(columns));
            var names = columns.ToArray();
            if (names.Length == 0 || names.Distinct(StringComparer.Ordinal).Count() != names.Length)
                throw new ArgumentException("Expected nonempty distinct columns.");
            return string.Join(", ", names.Select(Q));
        }
        internal string CreateIndex(string schema, string table, string name, IEnumerable<string> columns, bool unique = false)
        {
            return "CREATE " + (unique ? "UNIQUE " : "") + "INDEX " + Q(PostgreSqlIdentifierNormalizer.NormalizeGeneratedName(name))
                + " ON " + Table(schema, table) + " (" + Columns(columns) + ");";
        }
        internal string AddUnique(string schema, string table, string name, IEnumerable<string> columns)
        {
            return "ALTER TABLE " + Table(schema, table) + " ADD CONSTRAINT " + Q(PostgreSqlIdentifierNormalizer.NormalizeGeneratedName(name))
                + " UNIQUE (" + Columns(columns) + ");";
        }
        internal string AddForeignKey(string schema, string table, string name, IEnumerable<string> columns,
            string targetSchema, string targetTable, IEnumerable<string> targetColumns,
            PostgreSqlDeleteAction action = PostgreSqlDeleteAction.NoAction)
        {
            var source = columns?.ToArray() ?? throw new ArgumentNullException(nameof(columns));
            var target = targetColumns?.ToArray() ?? throw new ArgumentNullException(nameof(targetColumns));
            if (source.Length != target.Length) throw new ArgumentException("Foreign key column counts differ.");
            string delete;
            switch (action)
            {
                case PostgreSqlDeleteAction.NoAction: delete = "NO ACTION"; break;
                case PostgreSqlDeleteAction.Restrict: delete = "RESTRICT"; break;
                case PostgreSqlDeleteAction.Cascade: delete = "CASCADE"; break;
                case PostgreSqlDeleteAction.SetNull: delete = "SET NULL"; break;
                case PostgreSqlDeleteAction.SetDefault: delete = "SET DEFAULT"; break;
                default: throw new ArgumentOutOfRangeException(nameof(action));
            }
            return "ALTER TABLE " + Table(schema, table) + " ADD CONSTRAINT " + Q(PostgreSqlIdentifierNormalizer.NormalizeGeneratedName(name))
                + " FOREIGN KEY (" + Columns(source) + ") REFERENCES " + Table(targetSchema, targetTable)
                + " (" + Columns(target) + ") ON DELETE " + delete + ";";
        }
    }
}
