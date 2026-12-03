using System;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>SQL primitives for PostgreSQL.</summary>
    public sealed class PostgreSqlDatabaseDialect : IRockDatabaseDialect
    {
        /// <inheritdoc />
        public string QuoteIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier) || identifier.IndexOf('\0') >= 0)
                throw new ArgumentException("Invalid identifier.", nameof(identifier));
            return "\"" + identifier.Replace("\"", "\"\"") + "\"";
        }

        /// <inheritdoc />
        public string BooleanLiteral(bool value) => value ? "TRUE" : "FALSE";
        /// <inheritdoc />
        public string NewGuidExpression => "gen_random_uuid()";
    }
}
