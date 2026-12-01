using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class ConnectionTests
    {
        [TestMethod]
        public void CanConnectToPostgreSql17()
        {
            var cs = Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION");
            Assert.IsFalse(string.IsNullOrWhiteSpace(cs), "Set the test connection environment variable.");
            using (var connection = new NpgsqlConnection(cs))
            {
                connection.Open();
                using (var command = new NpgsqlCommand("SHOW server_version_num", connection))
                {
                    var version = Convert.ToInt32(command.ExecuteScalar());
                    Assert.IsTrue(version >= 170000 && version < 180000);
                }
            }
        }
    }
}
