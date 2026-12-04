using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class SchemaValidationTests
    {
        [TestMethod]
        public void ValidatesSchemaAndDetectsStructuralDrift()
        {
            using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION"));
            connection.Open();
            using var tx = connection.BeginTransaction();
            var schema = "rock_validate_" + Guid.NewGuid().ToString("N");
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            void Execute(string sql) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
            Execute("CREATE SCHEMA " + schema);
            var table = new PostgreSqlTableDefinition { Schema = schema, Name = "Example" };
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Id", ClrType = typeof(int), Identity = true });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "Name", ClrType = typeof(string), MaxLength = 40, Nullable = true });
            table.PrimaryKey.Add("Id");
            Execute(new PostgreSqlSchemaGenerator().CreateTable(table));
            var validator = new PostgreSqlSchemaValidator();
            Assert.AreEqual(0, validator.Validate(tx, new[] { table }).Count);
            Execute("ALTER TABLE " + schema + ".\"Example\" ALTER COLUMN \"Name\" TYPE varchar(80)");
            Assert.IsTrue(validator.Validate(tx, new[] { table }).Count > 0);
            Execute("DROP TABLE " + schema + ".\"Example\"");
            Assert.IsTrue(validator.Validate(tx, new[] { table }).Count > 0);
            tx.Rollback();
        }

        [TestMethod]
        public void ValidatesCompositeConstraintsAndIndexOrder()
        {
            using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION"));
            connection.Open();
            using var tx = connection.BeginTransaction();
            var schema = "rock_constraints_" + Guid.NewGuid().ToString("N");
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            void Execute(string sql) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
            Execute("CREATE SCHEMA " + schema);
            Execute("CREATE TABLE " + schema + ".parent (a integer, b integer, PRIMARY KEY(a,b))");
            Execute("CREATE TABLE " + schema + ".child (a integer, b integer)");
            var generator = new PostgreSqlConstraintGenerator();
            var validator = new PostgreSqlConstraintValidator();
            var columns = new[] { "a", "b" };
            var reverse = new[] { "b", "a" };
            Assert.IsFalse(validator.HasForeignKey(tx,schema,"child",columns,schema,"parent",columns,PostgreSqlDeleteAction.Cascade));
            Execute(generator.AddForeignKey(schema,"child","fk_child",columns,schema,"parent",columns,PostgreSqlDeleteAction.Cascade));
            Execute(generator.AddUnique(schema,"child","uq_child",columns));
            Execute(generator.CreateIndex(schema,"child","ix_child",reverse));
            Assert.IsTrue(validator.HasForeignKey(tx,schema,"child",columns,schema,"parent",columns,PostgreSqlDeleteAction.Cascade));
            Assert.IsFalse(validator.HasForeignKey(tx,schema,"child",columns,schema,"parent",columns,PostgreSqlDeleteAction.Restrict));
            Assert.IsTrue(validator.HasUnique(tx,schema,"child",columns));
            Assert.IsFalse(validator.HasUnique(tx,schema,"child",reverse));
            Assert.IsTrue(validator.HasIndex(tx,schema,"child",reverse,false));
            Assert.IsFalse(validator.HasIndex(tx,schema,"child",columns,false));
            tx.Rollback();
        }
        [TestMethod]
        public void DetectsDefaultAndSequenceDrift()
        {
            using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION"));
            connection.Open();
            using var tx = connection.BeginTransaction();
            var schema = "rock_identity_" + Guid.NewGuid().ToString("N");
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            void Execute(string sql) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
            Execute("CREATE SCHEMA " + schema);
            var table = new PostgreSqlTableDefinition { Schema = schema, Name = "probe" };
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "id", ClrType = typeof(int), Identity = true });
            table.Columns.Add(new PostgreSqlColumnDefinition { Name = "amount", ClrType = typeof(int), DefaultExpression = "7" });
            table.PrimaryKey.Add("id");
            Execute(new PostgreSqlSchemaGenerator().CreateTable(table));
            var validator = new PostgreSqlSchemaValidator();
            var sequence = new PostgreSqlIdentitySequence();
            Assert.AreEqual(0,validator.Validate(tx,new[] { table }).Count);
            Assert.IsTrue(sequence.IsAheadOfData(tx,schema,"probe","id"));
            Execute("INSERT INTO " + schema + ".probe (id) VALUES (100)");
            Assert.IsFalse(sequence.IsAheadOfData(tx,schema,"probe","id"));
            Execute(sequence.Synchronize(schema,"probe","id"));
            Assert.IsTrue(sequence.IsAheadOfData(tx,schema,"probe","id"));
            Execute("ALTER TABLE " + schema + ".probe ALTER COLUMN amount SET DEFAULT 8");
            Assert.IsTrue(System.Linq.Enumerable.Any(validator.Validate(tx,new[] { table }), x => x.Contains("default/generated expression mismatch")));
            Execute("ALTER TABLE " + schema + ".probe ALTER COLUMN id SET INCREMENT BY 2");
            Assert.IsTrue(System.Linq.Enumerable.Any(validator.Validate(tx,new[] { table }), x => x.Contains("identity sequence configuration mismatch")));
            Assert.ThrowsException<NotSupportedException>(() => sequence.IsAheadOfData(tx,schema,"probe","id"));
            tx.Rollback();
        }

    }
}
