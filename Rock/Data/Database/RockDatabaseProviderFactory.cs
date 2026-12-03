using System;
using System.Data.Common;
using Rock.Data.Database.SqlServer;
using Rock.Data.Database.PostgreSql;

namespace Rock.Data.Database
{
    /// <summary>
    /// Creates database provider implementations for supported database types.
    /// </summary>
    public static class RockDatabaseProviderFactory
    {
        /// <summary>
        /// Creates the provider for the specified database type.
        /// </summary>
        /// <param name="type">The requested database type.</param>
        /// <param name="postgreSqlFactory">The provider factory required for PostgreSQL; unused for SQL Server.</param>
        /// <returns>The configured database provider.</returns>
        /// <exception cref="InvalidOperationException">PostgreSQL was requested without a provider factory.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The database type is unsupported.</exception>
        public static IRockDatabaseProvider Create(RockDatabaseType type, DbProviderFactory postgreSqlFactory = null)
        {
            switch (type)
            {
                case RockDatabaseType.SqlServer:
                    return new SqlServerDatabaseProvider();
                case RockDatabaseType.PostgreSql:
                    return new PostgreSqlDatabaseProvider(postgreSqlFactory ??
                        throw new InvalidOperationException("An Npgsql provider factory must be supplied explicitly."));
                default:
                    throw new ArgumentOutOfRangeException(nameof(type));
            }
        }
    }
}
