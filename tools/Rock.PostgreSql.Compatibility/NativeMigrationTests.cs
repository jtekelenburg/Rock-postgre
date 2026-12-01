using System;
using System.Linq;
using System.Data.Entity.Migrations;
using System.Data.Entity.Migrations.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class NativeMigrationTests
    {
        [TestMethod]
        public void GeneratesAndExecutesCreateTable()
        {
            var schema = "rock_migration_" + Guid.NewGuid().ToString("N");
            var configuration = new DbMigrationsConfiguration<TestContext>();
            configuration.AutomaticMigrationsEnabled = false;
            configuration.SetSqlGenerator("Npgsql", new NpgsqlMigrationSqlGenerator());
            var generator = configuration.GetSqlGenerator("Npgsql");
            var table = new CreateTableOperation(schema + ".Example");
            table.Columns.Add(new ColumnModel(System.Data.Entity.Core.Metadata.Edm.PrimitiveTypeKind.Int32)
            {
                Name = "Id", IsNullable = false, IsIdentity = true
            });
            table.Columns.Add(new ColumnModel(System.Data.Entity.Core.Metadata.Edm.PrimitiveTypeKind.Guid)
            {
                Name = "Guid", IsNullable = false
            });
            var key = new AddPrimaryKeyOperation { Table = table.Name };
            key.Columns.Add("Id");
            table.PrimaryKey = key;
            var statements = generator.Generate(new MigrationOperation[] { table }, "17.0").ToList();
            Assert.IsTrue(statements.Count > 0);
            using (var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION")))
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                using (var cmd = new NpgsqlCommand("CREATE SCHEMA " + schema, connection, tx))
                {
                    cmd.ExecuteNonQuery();
                    foreach (var statement in statements)
                    {
                        Assert.IsFalse(statement.SuppressTransaction);
                        cmd.CommandText = statement.Sql;
                        cmd.ExecuteNonQuery();
                    }
                    cmd.CommandText = "INSERT INTO " + schema + ".\"Example\" (\"Guid\") VALUES (gen_random_uuid()) RETURNING \"Id\"";
                    Assert.AreEqual(1, (int)cmd.ExecuteScalar());
                    tx.Rollback();
                }
            }
        }
    }
}
