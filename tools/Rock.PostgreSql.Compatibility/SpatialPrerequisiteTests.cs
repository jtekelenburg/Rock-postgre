using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class SpatialPrerequisiteTests
    {
        [TestMethod]
        public void RejectsMissingTransaction()
        {
            Assert.ThrowsException<ArgumentException>(() => PostgreSqlSpatialPrerequisites.RequirePostGis(null));
        }

        [TestMethod]
        public void VerifiesExtensionAvailability()
        {
            var connectionString = Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION");
            Assert.IsFalse(string.IsNullOrWhiteSpace(connectionString));
            using (var connection = new NpgsqlConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    if (Environment.GetEnvironmentVariable("ROCK_REQUIRE_POSTGIS") == "1")
                        Assert.IsFalse(string.IsNullOrWhiteSpace(PostgreSqlSpatialPrerequisites.RequirePostGis(transaction)));
                    else
                        Assert.ThrowsException<NotSupportedException>(() => PostgreSqlSpatialPrerequisites.RequirePostGis(transaction));
                    transaction.Rollback();
                }
            }
        }
    }
}
