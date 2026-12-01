using System;
using System.Data.Common;

namespace Rock.Data.Database.PostgreSql
{
    public sealed class PostgreSqlDatabaseProvider : IRockDatabaseProvider
    {
        private readonly DbProviderFactory _factory;
        public PostgreSqlDatabaseProvider(DbProviderFactory factory)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }
        public RockDatabaseType DatabaseType => RockDatabaseType.PostgreSql;
        public IRockDatabaseDialect Dialect { get; } = new PostgreSqlDatabaseDialect();
        public DbConnection CreateConnection(string connectionString)
        {
            var connection = _factory.CreateConnection() ?? throw new InvalidOperationException("Provider did not create a connection.");
            try { connection.ConnectionString = connectionString; return connection; }
            catch { connection.Dispose(); throw; }
        }
        public DbParameter CreateParameter(string name, object value)
        {
            var parameter = _factory.CreateParameter() ?? throw new InvalidOperationException("Provider did not create a parameter.");
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            return parameter;
        }
    }
}
