using System;

namespace Rock.Data.Database.PostgreSql
{
    public sealed class PostgreSqlDatabaseDialect : IRockDatabaseDialect
    {
        public string QuoteIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier) || identifier.IndexOf('\0') >= 0)
                throw new ArgumentException("Invalid identifier.", nameof(identifier));
            return "\"" + identifier.Replace("\"", "\"\"") + "\"";
        }

        public string BooleanLiteral(bool value) => value ? "TRUE" : "FALSE";
        public string NewGuidExpression => "gen_random_uuid()";
    }
}
