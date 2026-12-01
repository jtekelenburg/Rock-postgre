using System;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlIdentitySequence
    {
        internal string Synchronize(string schema, string table, string column)
        {
            var dialect = new PostgreSqlDatabaseDialect();
            var qualified = dialect.QuoteIdentifier(schema) + "." + dialect.QuoteIdentifier(table);
            var field = dialect.QuoteIdentifier(column);
            Func<string, string> literal = value => "'" + value.Replace("'", "''") + "'";
            // Offline migration only; assumes ascending identity with start and minimum 1.
            return "SELECT setval(pg_get_serial_sequence(" + literal(qualified) + ", " + literal(column)
                + "), GREATEST(COALESCE(MAX(" + field + "), 1), 1), COALESCE(MAX(" + field + ") >= 1, FALSE)) FROM "
                + qualified + ";";
        }
    }
}
