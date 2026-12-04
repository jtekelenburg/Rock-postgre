using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>Session-owned migration lock. The caller must retain the same open connection.</summary>
    internal sealed class PostgreSqlMigrationLock : IDisposable
    {
        private const long LockKey = 0x524F434B4D494752L;
        private readonly DbConnection _connection;
        private bool _held;

        private PostgreSqlMigrationLock(DbConnection connection)
        {
            _connection = connection;
        }

        internal static PostgreSqlMigrationLock Acquire(DbConnection connection, TimeSpan timeout)
        {
            if (connection == null) throw new ArgumentNullException(nameof(connection));
            if (connection.State != ConnectionState.Open) throw new InvalidOperationException("An open connection is required.");
            if (timeout < TimeSpan.Zero || timeout > TimeSpan.FromDays(1)) throw new ArgumentOutOfRangeException(nameof(timeout));
            var handle = new PostgreSqlMigrationLock(connection);
            var elapsed = Stopwatch.StartNew();
            do
            {
                var remaining = timeout - elapsed.Elapsed;
                if (handle.Execute("SELECT pg_try_advisory_lock(@key)", remaining))
                {
                    handle._held = true;
                    return handle;
                }
                remaining = timeout - elapsed.Elapsed;
                if (remaining <= TimeSpan.Zero) break;
                Thread.Sleep(remaining < TimeSpan.FromMilliseconds(100) ? remaining : TimeSpan.FromMilliseconds(100));
            } while (elapsed.Elapsed < timeout);
            throw new TimeoutException("Timed out waiting for the PostgreSQL migration lock.");
        }

        private bool Execute(string sql, TimeSpan timeout)
        {
            using var command = _connection.CreateCommand();
            command.CommandText = sql;
            command.CommandTimeout = Math.Max(1, (int)Math.Ceiling(timeout.TotalSeconds));
            var parameter = command.CreateParameter();
            parameter.ParameterName = "key";
            parameter.DbType = DbType.Int64;
            parameter.Value = LockKey;
            command.Parameters.Add(parameter);
            return (bool)command.ExecuteScalar();
        }

        public void Dispose()
        {
            if (!_held) return;
            if (_connection.State != ConnectionState.Open)
                throw new InvalidOperationException("Migration lock connection was closed before release.");
            if (!Execute("SELECT pg_advisory_unlock(@key)", TimeSpan.FromSeconds(30)))
                throw new InvalidOperationException("PostgreSQL migration lock was not held by this session.");
            _held = false;
        }
    }
}
