namespace Rock.Data.Database
{
    /// <summary>Small provider-specific SQL primitives, not a SQL translator.</summary>
    public interface IRockDatabaseDialect
    {
        /// <summary>Quotes an identifier using the database provider's SQL syntax.</summary>
        string QuoteIdentifier(string identifier);
        /// <summary>Returns the SQL literal for a Boolean value.</summary>
        string BooleanLiteral(bool value);
        /// <summary>Gets the SQL expression that generates a new GUID.</summary>
        string NewGuidExpression { get; }
    }
}
