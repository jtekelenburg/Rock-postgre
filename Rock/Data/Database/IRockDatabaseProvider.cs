using System.Data.Common;

namespace Rock.Data.Database
{
    /// <summary>Provider-neutral connection and parameter creation.</summary>
    public interface IRockDatabaseProvider
    {
        /// <summary>Gets the database engine.</summary>
        RockDatabaseType DatabaseType { get; }
        /// <summary>Gets the provider-specific SQL dialect.</summary>
        IRockDatabaseDialect Dialect { get; }
        /// <summary>Creates a connection using the supplied connection string.</summary>
        DbConnection CreateConnection(string connectionString);
        /// <summary>Creates a named parameter, mapping null to database null.</summary>
        DbParameter CreateParameter(string name, object value);
    }
}
