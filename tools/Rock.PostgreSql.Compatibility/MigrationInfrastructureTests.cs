using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    [DoNotParallelize]
    public class MigrationInfrastructureTests
    {
        private static NpgsqlConnection Open()
        {
            var cs = Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION");
            Assert.IsFalse(string.IsNullOrWhiteSpace(cs));
            var connection = new NpgsqlConnection(cs);
            connection.Open();
            return connection;
        }

        [TestMethod]
        public void AdvisoryLockExcludesOtherSession()
        {
            using var first = Open();
            using var second = Open();
            using (PostgreSqlMigrationLock.Acquire(first, TimeSpan.Zero))
            {
                Assert.ThrowsException<TimeoutException>(() =>
                    PostgreSqlMigrationLock.Acquire(second, TimeSpan.FromMilliseconds(200)));
            }
            using var acquired = PostgreSqlMigrationLock.Acquire(second, TimeSpan.FromSeconds(2));
        }

        [TestMethod]
        public void HistoryRecordRollsBackWithTransaction()
        {
            using var connection = Open();
            using var held = PostgreSqlMigrationLock.Acquire(connection, TimeSpan.FromSeconds(5));
            using var transaction = connection.BeginTransaction();
            PostgreSqlMigrationHistory.EnsureCreated(transaction);
            var id = DateTime.UtcNow.Ticks;
            PostgreSqlMigrationHistory.Record(transaction,id,"RollbackProbe","1.0","1.0",0);
            Assert.IsTrue(PostgreSqlMigrationHistory.ReadAppliedIds(transaction).Contains(id));
            transaction.Rollback();
            using var check = connection.BeginTransaction();
            PostgreSqlMigrationHistory.EnsureCreated(check);
            Assert.IsFalse(PostgreSqlMigrationHistory.ReadAppliedIds(check).Contains(id));
            check.Rollback();
        }

        [TestMethod]
        public void FailedMigrationRollsBackDdl()
        {
            using var connection = Open();
            using var held = PostgreSqlMigrationLock.Acquire(connection, TimeSpan.FromSeconds(5));
            var table = "rock_probe_" + Guid.NewGuid().ToString("N");
            Assert.ThrowsException<InvalidOperationException>(() =>
                PostgreSqlMigrationExecutor.Apply(connection,DateTime.UtcNow.Ticks,"FailureProbe","1.0","1.0",tx =>
                {
                    using var cmd = connection.CreateCommand();
                    cmd.Transaction = (NpgsqlTransaction)tx;
                    cmd.CommandText = "CREATE TABLE public." + table + " (id integer)";
                    cmd.ExecuteNonQuery();
                    throw new InvalidOperationException("Intentional failure");
                }));
            using var verify = connection.CreateCommand();
            verify.CommandText = "SELECT to_regclass('public." + table + "') IS NULL";
            Assert.IsTrue((bool)verify.ExecuteScalar());
        }
    }
}
