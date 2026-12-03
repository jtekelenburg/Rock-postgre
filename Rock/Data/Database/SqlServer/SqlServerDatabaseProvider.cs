using System;
using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace Rock.Data.Database.SqlServer
{
    /// <summary>Connection and parameter creation for SQL Server.</summary>
    public sealed class SqlServerDatabaseProvider : IRockDatabaseProvider
    {
        /// <inheritdoc />
        public RockDatabaseType DatabaseType => RockDatabaseType.SqlServer;
        /// <inheritdoc />
        public IRockDatabaseDialect Dialect { get; } = new SqlServerDatabaseDialect();
        /// <inheritdoc />
        public DbConnection CreateConnection(string connectionString) => new SqlConnection(connectionString);
        /// <inheritdoc />
        public DbParameter CreateParameter(string name, object value) =>
            new SqlParameter { ParameterName = name, Value = value ?? DBNull.Value };
    }
}
