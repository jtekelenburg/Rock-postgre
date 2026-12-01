using System;
using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace Rock.Data.Database.SqlServer
{
    public sealed class SqlServerDatabaseProvider : IRockDatabaseProvider
    {
        public RockDatabaseType DatabaseType => RockDatabaseType.SqlServer;
        public IRockDatabaseDialect Dialect { get; } = new SqlServerDatabaseDialect();
        public DbConnection CreateConnection(string connectionString) => new SqlConnection(connectionString);
        public DbParameter CreateParameter(string name, object value) =>
            new SqlParameter { ParameterName = name, Value = value ?? DBNull.Value };
    }
}
