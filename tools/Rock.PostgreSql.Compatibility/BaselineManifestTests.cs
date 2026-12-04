using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class BaselineManifestTests
    {
        private static PostgreSqlTableDefinition Table(string schema)
        {
            var table = new PostgreSqlTableDefinition { Schema = schema, Name = "probe" };
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "id", ClrType = typeof(int), Identity = true });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "code", ClrType = typeof(int) });
            table.PrimaryKey.Add("id");
            return table;
        }

        [TestMethod]
        public void ExportsDeterministicIdentityInventory()
        {
            var version = new Version(21,0,3);
            var first = new PostgreSqlBaselineManifest(version, new[] { Table("z"), Table("a") });
            var second = new PostgreSqlBaselineManifest(version, new[] { Table("a"), Table("z") });
            Assert.AreEqual(first.ExportIdentityInventory(), second.ExportIdentityInventory());
            var json = Newtonsoft.Json.Linq.JObject.Parse(first.ExportIdentityInventory());
            Assert.AreEqual(1, (int)json["formatVersion"]);
            Assert.AreEqual(6, json["items"].Count());
        }

        [TestMethod]
        public void RejectsEmptyAndDuplicateManifest()
        {
            var version = new Version(21,0,3);
            Assert.ThrowsException<ArgumentException>(() =>
                new PostgreSqlBaselineManifest(version, Array.Empty<PostgreSqlTableDefinition>()));
            Assert.ThrowsException<ArgumentException>(() =>
                new PostgreSqlBaselineManifest(version, new[] { Table("dbo"), Table("dbo") }));
        }

        [TestMethod]
        public void ReportsMissingConstraintAndAcceptsMatchingBaseline()
        {
            using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION"));
            connection.Open();
            using var tx = connection.BeginTransaction();
            var schema = "rock_manifest_" + Guid.NewGuid().ToString("N");
            var table = Table(schema);
            var manifest = new PostgreSqlBaselineManifest(new Version(21,0,3), new[] { table });
            manifest.RequireUnique(schema,"probe",new[] { "code" });
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            void Execute(string sql) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
            Execute("CREATE SCHEMA " + schema);
            Execute(new PostgreSqlSchemaGenerator().CreateTable(table));
            Assert.IsTrue(manifest.Validate(tx).Any(x => x.StartsWith("Unique:",StringComparison.Ordinal)));
            Execute(new PostgreSqlConstraintGenerator().AddUnique(schema,"probe","uq_probe_code",new[] { "code" }));
            Assert.AreEqual(0,manifest.Validate(tx).Count);
            Assert.AreEqual(new Version(21,0,3),manifest.Version);
            tx.Rollback();
        }
    }
}
