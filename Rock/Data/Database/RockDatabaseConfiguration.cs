using System;
namespace Rock.Data.Database
{
    public static class RockDatabaseConfiguration
    {
        public static RockDatabaseType FromInvariantName(string name)
        {
            switch (name)
            {
                case "System.Data.SqlClient":
                case "Microsoft.Data.SqlClient":
                    return RockDatabaseType.SqlServer;
                case "Npgsql":
                    return RockDatabaseType.PostgreSql;
                default:
                    throw new NotSupportedException("Unsupported database provider invariant.");
            }
        }
    }
}
