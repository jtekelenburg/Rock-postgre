using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>Transactional history storage for native PostgreSQL migrations.</summary>
    internal static class PostgreSqlMigrationHistory
    {
        internal static void EnsureCreated(DbTransaction transaction)
        {
            using var command = CreateCommand(transaction, @"CREATE TABLE IF NOT EXISTS public.rock_migration (
                migration_id bigint PRIMARY KEY,
                migration_name varchar(250) NOT NULL,
                target_version varchar(50) NOT NULL,
                applied_version varchar(50) NOT NULL,
                applied_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
                duration_milliseconds bigint NOT NULL CHECK (duration_milliseconds >= 0)
            )");
            command.ExecuteNonQuery();
        }

        internal static HashSet<long> ReadAppliedIds(DbTransaction transaction)
        {
            using var command = CreateCommand(transaction, "SELECT migration_id FROM public.rock_migration");
            using var reader = command.ExecuteReader();
            var ids = new HashSet<long>();
            while (reader.Read()) ids.Add(reader.GetInt64(0));
            return ids;
        }

        internal static void Record(DbTransaction transaction, long id, string name,
            string targetVersion, string appliedVersion, long durationMilliseconds)
        {
            using var command = CreateCommand(transaction, @"INSERT INTO public.rock_migration
                (migration_id, migration_name, target_version, applied_version, duration_milliseconds)
                VALUES (@id, @name, @target, @applied, @duration)");
            Add(command, "id", DbType.Int64, id);
            Add(command, "name", DbType.String, name);
            Add(command, "target", DbType.String, targetVersion);
            Add(command, "applied", DbType.String, appliedVersion);
            Add(command, "duration", DbType.Int64, durationMilliseconds);
            command.ExecuteNonQuery();
        }

        private static DbCommand CreateCommand(DbTransaction transaction, string sql)
        {
            if (transaction == null) throw new ArgumentNullException(nameof(transaction));
            var connection = transaction.Connection ?? throw new InvalidOperationException("An active transaction is required.");
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            return command;
        }

        private static void Add(DbCommand command, string name, DbType type, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.DbType = type;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
    }
}
