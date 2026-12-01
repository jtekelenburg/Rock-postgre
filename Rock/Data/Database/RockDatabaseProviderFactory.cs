using System;
using System.Data.Common;
using Rock.Data.Database.SqlServer;
using Rock.Data.Database.PostgreSql;

namespace Rock.Data.Database
{
    public static class RockDatabaseProviderFactory
    {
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
