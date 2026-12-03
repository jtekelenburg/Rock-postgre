using System;
using System.Data.Common;

namespace Rock.Data.Database
{
    /// <summary>
    /// Creates and opens connections through a configured database provider.
    /// </summary>
    public sealed class RockDatabaseConnectionFactory
    {
        private readonly IRockDatabaseProvider _provider;
        /// <summary>
        /// Initializes a connection factory.
        /// </summary>
        /// <param name="provider">The database provider used to create connections.</param>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public RockDatabaseConnectionFactory(IRockDatabaseProvider provider)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }
        /// <summary>
        /// Creates a connection using the configured provider.
        /// </summary>
        /// <param name="connectionString">The provider-specific connection string.</param>
        /// <returns>The connection, which the caller must dispose.</returns>
        public DbConnection Create(string connectionString) => _provider.CreateConnection(connectionString);
        /// <summary>
        /// Creates and opens a connection, disposing it if opening fails.
        /// </summary>
        /// <param name="connectionString">The provider-specific connection string.</param>
        /// <returns>The open connection, which the caller must dispose.</returns>
        public DbConnection Open(string connectionString)
        {
            var connection = Create(connectionString);
            try { connection.Open(); return connection; }
            catch { connection.Dispose(); throw; }
        }
    }
}
