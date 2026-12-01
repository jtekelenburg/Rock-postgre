using System;
using System.Data.Common;

namespace Rock.Data.Database
{
    public static class RockDatabaseConnectionInfo
    {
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
