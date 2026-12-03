using System;

namespace Rock.Data.Database.SqlServer
{
    /// <summary>SQL primitives for SQL Server.</summary>
    public sealed class SqlServerDatabaseDialect : IRockDatabaseDialect
    {
        /// <inheritdoc />
        public string QuoteIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier))
                throw new ArgumentException("Identifier is required.", nameof(identifier));
            return "[" + identifier.Replace("]", "]]") + "]";
        }

        /// <inheritdoc />
        public string BooleanLiteral(bool value) => value ? "1" : "0";
        /// <inheritdoc />
        public string NewGuidExpression => "NEWID()";
    }
}
