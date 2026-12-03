using System;
using System.Data.Common;

namespace Rock.Data.Database
{
    /// <summary>
    /// Identifies supported database types from concrete connection types.
    /// </summary>
    public static class RockDatabaseConnectionInfo
    {
        /// <summary>
        /// Detects the database type using the connection's full runtime type name.
        /// </summary>
        /// <param name="connection">The connection to inspect.</param>
        /// <returns>The detected database type.</returns>
        /// <exception cref="ArgumentNullException">The connection is null.</exception>
        /// <exception cref="NotSupportedException">The connection type is unsupported.</exception>
        public static RockDatabaseType Detect(DbConnection connection)
        {
            if (connection == null) throw new ArgumentNullException(nameof(connection));
            switch (connection.GetType().FullName)
            {
                case "System.Data.SqlClient.SqlConnection":
                case "Microsoft.Data.SqlClient.SqlConnection":
                    return RockDatabaseType.SqlServer;
                case "Npgsql.NpgsqlConnection":
                    return RockDatabaseType.PostgreSql;
                default:
                    throw new NotSupportedException("Unsupported database connection type.");
            }
        }
    }
}
