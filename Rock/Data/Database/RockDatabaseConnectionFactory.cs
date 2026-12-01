using System;
using System.Data.Common;

namespace Rock.Data.Database
{
    public sealed class RockDatabaseConnectionFactory
    {
        private readonly IRockDatabaseProvider _provider;
        public RockDatabaseConnectionFactory(IRockDatabaseProvider provider)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }
        public DbConnection Create(string connectionString) => _provider.CreateConnection(connectionString);
        public DbConnection Open(string connectionString)
        {
            var connection = Create(connectionString);
            try { connection.Open(); return connection; }
            catch { connection.Dispose(); throw; }
        }
    }
}
