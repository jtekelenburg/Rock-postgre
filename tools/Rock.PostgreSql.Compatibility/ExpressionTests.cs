using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class ExpressionTests
    {
        [TestMethod]
        public void RejectsConflictingExpressions()
        {
            var table = new PostgreSqlTableDefinition { Schema = "dbo", Name = "Example" };
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Id", ClrType = typeof(int), Identity = true, DefaultExpression = "1" });
            Assert.ThrowsException<ArgumentException>(() => new PostgreSqlSchemaGenerator().CreateTable(table));
        }

        [TestMethod]
        public void DefaultsAndGeneratedValuesWork()
        {
            var schema = "rock_expr_" + Guid.NewGuid().ToString("N");
            var q = new PostgreSqlDatabaseDialect().QuoteIdentifier(schema);
            var table = new PostgreSqlTableDefinition { Schema = schema, Name = "Example" };
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Id", ClrType = typeof(int), Identity = true });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Guid", ClrType = typeof(Guid), DefaultExpression = "gen_random_uuid()" });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Created", ClrType = typeof(DateTime), DefaultExpression = "LOCALTIMESTAMP" });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Active", ClrType = typeof(bool), DefaultExpression = "TRUE" });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Quantity", ClrType = typeof(int), DefaultExpression = "2" });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Price", ClrType = typeof(decimal), Precision = 18, Scale = 2, DefaultExpression = "3.50" });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Total", ClrType = typeof(decimal), Precision = 18, Scale = 2, GeneratedExpression = "\"Quantity\" * \"Price\"" });
            table.PrimaryKey.Add("Id");
            using (var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION")))
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                using (var cmd = new NpgsqlCommand("CREATE SCHEMA " + q, connection, tx))
                {
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = new PostgreSqlSchemaGenerator().CreateTable(table);
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "INSERT INTO " + q + ".\"Example\" DEFAULT VALUES RETURNING \"Guid\", \"Created\" = LOCALTIMESTAMP, \"Active\", \"Total\"";
                    using (var reader = cmd.ExecuteReader())
                    {
                        Assert.IsTrue(reader.Read());
                        Assert.AreNotEqual(Guid.Empty, reader.GetGuid(0));
                        Assert.IsTrue(reader.GetBoolean(1));
                        Assert.IsTrue(reader.GetBoolean(2));
                        Assert.AreEqual(7m, reader.GetDecimal(3));
                    }
                    cmd.CommandText = "UPDATE " + q + ".\"Example\" SET \"Quantity\" = 4 RETURNING \"Total\"";
                    Assert.AreEqual(14m, (decimal)cmd.ExecuteScalar());
                    tx.Rollback();
                }
            }
        }
    }
}
