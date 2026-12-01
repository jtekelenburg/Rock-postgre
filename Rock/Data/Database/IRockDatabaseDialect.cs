namespace Rock.Data.Database
{
    /// <summary>Small provider-specific SQL primitives, not a SQL translator.</summary>
    public interface IRockDatabaseDialect
    {
        string QuoteIdentifier(string identifier);
        string BooleanLiteral(bool value);
        string NewGuidExpression { get; }
    }
}
