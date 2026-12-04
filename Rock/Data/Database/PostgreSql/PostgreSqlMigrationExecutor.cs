using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>Executes one explicitly supplied native migration and its history entry atomically.
    /// The caller must hold the migration advisory lock and validate the baseline first.</summary>
    internal static class PostgreSqlMigrationExecutor
    {
        internal static bool Apply(DbConnection connection, long id, string name,
            string targetVersion, string appliedVersion, Action<DbTransaction> migrate)
        {
            if (connection == null) throw new ArgumentNullException(nameof(connection));
            if (connection.State != ConnectionState.Open) throw new InvalidOperationException("An open connection is required.");
            if (migrate == null) throw new ArgumentNullException(nameof(migrate));
            if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
            if (string.IsNullOrWhiteSpace(name) || name.Length > 250) throw new ArgumentException("Invalid migration name.", nameof(name));
            if (!Version.TryParse(targetVersion, out _) || targetVersion.Length > 50) throw new ArgumentException("Invalid target version.", nameof(targetVersion));
            if (!Version.TryParse(appliedVersion, out _) || appliedVersion.Length > 50) throw new ArgumentException("Invalid applied version.", nameof(appliedVersion));

            using var transaction = connection.BeginTransaction();
            PostgreSqlMigrationHistory.EnsureCreated(transaction);
            if (PostgreSqlMigrationHistory.ReadAppliedIds(transaction).Contains(id))
            {
                transaction.Commit();
                return false;
            }

            var elapsed = Stopwatch.StartNew();
            migrate(transaction);
            PostgreSqlMigrationHistory.Record(transaction, id, name, targetVersion,
                appliedVersion, elapsed.ElapsedMilliseconds);
            transaction.Commit();
            return true;
        }
    }
}
