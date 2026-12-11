using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Spatial
{
    [TestClass]
    public class SpatialTypeTests
    {
        [TestMethod]
        public void RejectsInvalidMappingInputs()
        {
            Assert.ThrowsException<ArgumentException>(() => PostgreSqlSpatialTypeMapper.Geography("POINT); DROP TABLE x;--", 4326));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PostgreSqlSpatialTypeMapper.Geography("Point", 0));
        }

        [DataTestMethod]
        [DataRow(4326)]
        [DataRow(4269)]
        public void AcceptsGeographicSrid(int srid)
        {
            using (var connection = Open())
            using (var transaction = connection.BeginTransaction())
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                PostgreSqlSpatialPrerequisites.RequirePostGis(transaction);
                command.CommandText = "CREATE TEMP TABLE spatial_probe (value " +
                    PostgreSqlSpatialTypeMapper.Geography("Point", srid) + ")";
                command.ExecuteNonQuery();
                transaction.Rollback();
            }
        }

        [TestMethod]
        public void RejectsProjectedSrid()
        {
            using (var connection = Open())
            using (var transaction = connection.BeginTransaction())
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                PostgreSqlSpatialPrerequisites.RequirePostGis(transaction);
                command.CommandText = "CREATE TEMP TABLE spatial_probe (value " +
                    PostgreSqlSpatialTypeMapper.Geography("Point", 3857) + ")";
                Assert.ThrowsException<PostgresException>(() => command.ExecuteNonQuery());
                transaction.Rollback();
            }
        }

        private static NpgsqlConnection Open()
        {
            var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION"));
            try { connection.Open(); return connection; }
            catch { connection.Dispose(); throw; }
        }
    }
}
