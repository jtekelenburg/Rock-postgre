using System;
using System.Data.Common;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>Connection and parameter creation for PostgreSQL.</summary>
    public sealed class PostgreSqlDatabaseProvider : IRockDatabaseProvider
    {
        private readonly DbProviderFactory _factory;
        /// <summary>Initializes the provider with the supplied ADO.NET factory.</summary>
        public PostgreSqlDatabaseProvider(DbProviderFactory factory)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }
        /// <inheritdoc />
        public RockDatabaseType DatabaseType => RockDatabaseType.PostgreSql;
        /// <inheritdoc />
        public IRockDatabaseDialect Dialect { get; } = new PostgreSqlDatabaseDialect();
        /// <inheritdoc />
        public DbConnection CreateConnection(string connectionString)
        {
            var connection = _factory.CreateConnection() ?? throw new InvalidOperationException("Provider did not create a connection.");
            try { connection.ConnectionString = connectionString; return connection; }
            catch { connection.Dispose(); throw; }
        }
        /// <inheritdoc />
        public DbParameter CreateParameter(string name, object value)
        {
            var parameter = _factory.CreateParameter() ?? throw new InvalidOperationException("Provider did not create a parameter.");
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            return parameter;
        }
    }
}
