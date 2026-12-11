using System;
using System.Data;
using System.Data.Common;

namespace Rock.Data.Database.PostgreSql
{
    internal static class PostgreSqlSpatialPrerequisites
    {
        internal static string RequirePostGis(DbTransaction transaction)
        {
            if (transaction == null || transaction.Connection == null)
                throw new ArgumentException("An active transaction is required.", nameof(transaction));
            using (var command = transaction.Connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = @"SELECT e.extversion
                    FROM pg_catalog.pg_extension e
                    JOIN pg_catalog.pg_type t ON t.typnamespace = e.extnamespace
                    WHERE e.extname = 'postgis' AND t.typname = 'geography'
                    AND pg_catalog.pg_type_is_visible(t.oid)";
                var version = command.ExecuteScalar() as string;
                if (string.IsNullOrWhiteSpace(version))
                    throw new NotSupportedException("PostGIS geography must be installed and visible before spatial schema deployment.");
                return version;
            }
        }
    }
}
