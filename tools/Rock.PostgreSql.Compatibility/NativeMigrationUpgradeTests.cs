using System;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Migrations.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class NativeMigrationUpgradeTests
    {
        [TestMethod]
        public void AddsRenamesIndexesAndDropsColumn()
        {
            var schema = "rock_upgrade_" + Guid.NewGuid().ToString("N");
            var table = schema + ".Example";
            var qualified = schema + ".\"Example\"";
            var generator = new NpgsqlMigrationSqlGenerator();
            using (var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION")))
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                using (var cmd = new NpgsqlCommand("CREATE SCHEMA " + schema, connection, tx))
                {
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "CREATE TABLE " + qualified + " (\"Id\" integer PRIMARY KEY)";
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "INSERT INTO " + qualified + " VALUES (1)";
                    cmd.ExecuteNonQuery();
                    Action<MigrationOperation> apply = operation =>
                    {
                        foreach (var statement in generator.Generate(new[] { operation }, "17.0"))
                        {
                            Assert.IsFalse(statement.SuppressTransaction);
                            cmd.CommandText = statement.Sql;
                            cmd.ExecuteNonQuery();
                        }
                    };
                    apply(new AddColumnOperation(table, new ColumnModel(PrimitiveTypeKind.Int32)
                    {
                        Name = "Score", IsNullable = false, DefaultValue = 7
                    }));
                    cmd.CommandText = "SELECT \"Score\" FROM " + qualified;
                    Assert.AreEqual(7, (int)cmd.ExecuteScalar());
                    apply(new RenameColumnOperation(table, "Score", "Rating"));
                    var index = new CreateIndexOperation { Table = table, Name = "IX_Rating", IsUnique = true };
                    index.Columns.Add("Rating");
                    apply(index);
                    cmd.CommandText = "SELECT count(*) FROM pg_indexes WHERE schemaname = '" + schema + "' AND indexname = 'IX_Rating'";
                    Assert.AreEqual(1L, (long)cmd.ExecuteScalar());
                    apply(new DropIndexOperation { Table = table, Name = "IX_Rating" });
                    apply(new DropColumnOperation(table, "Rating"));
                    cmd.CommandText = "SELECT count(*) FROM information_schema.columns WHERE table_schema = '" + schema + "' AND table_name = 'Example' AND column_name = 'Rating'";
                    Assert.AreEqual(0L, (long)cmd.ExecuteScalar());
                    cmd.CommandText = "SELECT \"Id\" FROM " + qualified;
                    Assert.AreEqual(1, (int)cmd.ExecuteScalar());
                    tx.Rollback();
                }
            }
        }
    }
}
