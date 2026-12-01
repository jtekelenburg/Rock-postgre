using System;

namespace Rock.Data.Database.SqlServer
{
    public sealed class SqlServerDatabaseDialect : IRockDatabaseDialect
    {
        public string QuoteIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier))
                throw new ArgumentException("Identifier is required.", nameof(identifier));
            return "[" + identifier.Replace("]", "]]") + "]";
        }

        public string BooleanLiteral(bool value) => value ? "1" : "0";
        public string NewGuidExpression => "NEWID()";
    }
}
