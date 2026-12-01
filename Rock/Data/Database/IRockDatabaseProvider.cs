using System.Data.Common;

namespace Rock.Data.Database
{
    /// <summary>Provider-neutral connection and parameter creation.</summary>
    public interface IRockDatabaseProvider
    {
        RockDatabaseType DatabaseType { get; }
        IRockDatabaseDialect Dialect { get; }
        DbConnection CreateConnection(string connectionString);
        DbParameter CreateParameter(string name, object value);
    }
}
