using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class LiveSchemaTests
    {
        [TestMethod]
        public void GeneratedTablesEnforceForeignKeysAndCascade()
        {
            var connectionString = Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION");
            Assert.IsFalse(string.IsNullOrWhiteSpace(connectionString));
            var schema = "rock_test_" + Guid.NewGuid().ToString("N");
            using (var connection = new NpgsqlConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    var dialect = new PostgreSqlDatabaseDialect();
                    var q = dialect.QuoteIdentifier(schema);
                    Action<string> execute = sql =>
                    {
                        using (var command = new NpgsqlCommand(sql, connection, transaction))
                            command.ExecuteNonQuery();
                    };
                    execute("CREATE SCHEMA " + q);
                    var parent = new PostgreSqlTableDefinition { Schema = schema, Name = "Parent" };
                    parent.Columns.Add(new PostgreSqlColumnDefinition { Name = "Id", ClrType = typeof(int), Identity = true });
                    parent.PrimaryKey.Add("Id");
                    var child = new PostgreSqlTableDefinition { Schema = schema, Name = "Child" };
                    child.Columns.Add(new PostgreSqlColumnDefinition { Name = "Id", ClrType = typeof(int), Identity = true });
                    child.Columns.Add(new PostgreSqlColumnDefinition { Name = "ParentId", ClrType = typeof(int) });
                    child.PrimaryKey.Add("Id");
                    var generator = new PostgreSqlSchemaGenerator();
                    var constraints = new PostgreSqlConstraintGenerator();
                    execute(generator.CreateTable(parent));
                    execute(generator.CreateTable(child));
                    execute(constraints.AddForeignKey(schema, "Child", "FK_Child_Parent", new[] { "ParentId" },
                        schema, "Parent", new[] { "Id" }, PostgreSqlDeleteAction.Cascade));
                    execute(constraints.CreateIndex(schema, "Child", "IX_Child_ParentId", new[] { "ParentId" }));
                    execute("INSERT INTO " + q + ".\"Parent\" DEFAULT VALUES");
                    execute("INSERT INTO " + q + ".\"Child\" (\"ParentId\") VALUES (1)");
                    execute("DELETE FROM " + q + ".\"Parent\" WHERE \"Id\" = 1");
                    using (var command = new NpgsqlCommand("SELECT COUNT(*) FROM " + q + ".\"Child\"", connection, transaction))
                        Assert.AreEqual(0L, (long)command.ExecuteScalar());
                    execute("SAVEPOINT invalid_fk");
                    var error = Assert.ThrowsException<PostgresException>(() =>
                        execute("INSERT INTO " + q + ".\"Child\" (\"ParentId\") VALUES (999)"));
                    Assert.AreEqual("23503", error.SqlState);
                    execute("ROLLBACK TO SAVEPOINT invalid_fk");
                    transaction.Rollback();
                }
            }
        }
    }
}
