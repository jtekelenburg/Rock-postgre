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
        [TestMethod]
        public void SuccessfulMigrationIsRecordedAndNotRepeated()
        {
            using var connection = Open();
            using var held = PostgreSqlMigrationLock.Acquire(connection, TimeSpan.FromSeconds(5));
            var id = DateTime.UtcNow.Ticks;
            var table = "rock_probe_" + Guid.NewGuid().ToString("N");
            try
            {
                Assert.IsTrue(PostgreSqlMigrationExecutor.Apply(connection,id,"SuccessProbe","1.0","1.0",tx =>
                {
                    using var cmd = connection.CreateCommand();
                    cmd.Transaction = (NpgsqlTransaction)tx;
                    cmd.CommandText = "CREATE TABLE public." + table + " (id integer)";
                    cmd.ExecuteNonQuery();
                }));
                Assert.IsFalse(PostgreSqlMigrationExecutor.Apply(connection,id,"SuccessProbe","1.0","1.0",tx =>
                    Assert.Fail("Already applied migration must not execute again.")));
                using var check = connection.BeginTransaction();
                Assert.IsTrue(PostgreSqlMigrationHistory.ReadAppliedIds(check).Contains(id));
                using var verify = connection.CreateCommand();
                verify.Transaction = check;
                verify.CommandText = "SELECT to_regclass('public." + table + "') IS NOT NULL";
                Assert.IsTrue((bool)verify.ExecuteScalar());
                check.Commit();
            }
            finally
            {
                using var cleanup = connection.CreateCommand();
                cleanup.CommandText = "DROP TABLE IF EXISTS public." + table;
                cleanup.ExecuteNonQuery();
                cleanup.CommandText = "DELETE FROM public.rock_migration WHERE migration_id=@id";
                cleanup.Parameters.AddWithValue("id",id);
                cleanup.ExecuteNonQuery();
            }
        }

        [TestMethod]
        public void SuccessfulMigrationIsRecordedAndNotRepeated()
        {
            using var connection = Open();
            using var held = PostgreSqlMigrationLock.Acquire(connection, TimeSpan.FromSeconds(5));
            var id = DateTime.UtcNow.Ticks;
            var table = "rock_probe_" + Guid.NewGuid().ToString("N");
            try
            {
                Assert.IsTrue(PostgreSqlMigrationExecutor.Apply(connection,id,"SuccessProbe","1.0","1.0",tx =>
                {
                    using var cmd = connection.CreateCommand();
                    cmd.Transaction = (NpgsqlTransaction)tx;
                    cmd.CommandText = "CREATE TABLE public." + table + " (id integer)";
                    cmd.ExecuteNonQuery();
                }));
                Assert.IsFalse(PostgreSqlMigrationExecutor.Apply(connection,id,"SuccessProbe","1.0","1.0",
                    tx => throw new InvalidOperationException("Already applied migration was repeated")));
                using var check = connection.BeginTransaction();
                Assert.IsTrue(PostgreSqlMigrationHistory.ReadAppliedIds(check).Contains(id));
                using var verify = connection.CreateCommand();
                verify.Transaction = check;
                verify.CommandText = "SELECT to_regclass('public." + table + "') IS NOT NULL";
                Assert.IsTrue((bool)verify.ExecuteScalar());
                check.Commit();
            }
            finally
            {
                using var cleanup = connection.BeginTransaction();
                PostgreSqlMigrationHistory.EnsureCreated(cleanup);
                using var cmd = connection.CreateCommand();
                cmd.Transaction = cleanup;
                cmd.CommandText = "DROP TABLE IF EXISTS public." + table;
                cmd.ExecuteNonQuery();
                cmd.CommandText = "DELETE FROM public.rock_migration WHERE migration_id=@id";
                cmd.Parameters.AddWithValue("id",id);
                cmd.ExecuteNonQuery();
                cleanup.Commit();
            }
        }

        [TestMethod]
        public void LockRejectsInvalidTimeoutAndClosedConnection()
        {
            using var connection = Open();
            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                PostgreSqlMigrationLock.Acquire(connection, TimeSpan.FromMilliseconds(-1)));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                PostgreSqlMigrationLock.Acquire(connection, TimeSpan.FromDays(2)));
            connection.Close();
            Assert.ThrowsException<InvalidOperationException>(() =>
                PostgreSqlMigrationLock.Acquire(connection, TimeSpan.Zero));
        }

        [TestMethod]
        public void LockIsReleasedAfterException()
        {
            using var first = Open();
            using var second = Open();
            Assert.ThrowsException<InvalidOperationException>(() =>
            {
                using var held = PostgreSqlMigrationLock.Acquire(first, TimeSpan.FromSeconds(5));
                throw new InvalidOperationException("Intentional failure");
            });
            using var recovered = PostgreSqlMigrationLock.Acquire(second, TimeSpan.FromSeconds(5));
        }

        [TestMethod]
        public void DisposingLockTwiceDoesNotReleaseAnotherAcquisition()
        {
            using var first = Open();
            using var second = Open();
            var original = PostgreSqlMigrationLock.Acquire(first, TimeSpan.FromSeconds(5));
            original.Dispose();
            using var current = PostgreSqlMigrationLock.Acquire(first, TimeSpan.FromSeconds(5));
            original.Dispose();
            Assert.ThrowsException<TimeoutException>(() =>
                PostgreSqlMigrationLock.Acquire(second, TimeSpan.Zero));
        }

    }
}
