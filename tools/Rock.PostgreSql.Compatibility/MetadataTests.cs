using System;
using System.Linq;
using System.Data.Entity;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    public class MetadataParent
    {
        public int Id { get; set; }
    }

    public class MetadataChild
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public virtual MetadataParent Parent { get; set; }
    }

    [DbConfigurationType(typeof(PostgreSqlConfiguration))]
    public class MetadataContext : DbContext
    {
        static MetadataContext() { Database.SetInitializer<MetadataContext>(null); }
        public MetadataContext(string cs) : base(new NpgsqlConnection(cs), true) { }
        public DbSet<MetadataParent> Parents { get; set; }
        public DbSet<MetadataChild> Children { get; set; }
        protected override void OnModelCreating(DbModelBuilder builder)
        {
            builder.HasDefaultSchema("rock_metadata");
            builder.Entity<MetadataParent>().ToTable("Parent");
            builder.Entity<MetadataChild>().ToTable("Child");
            builder.Entity<MetadataChild>().HasRequired(x => x.Parent)
                .WithMany().HasForeignKey(x => x.ParentId).WillCascadeOnDelete(true);
        }
    }

    [TestClass]
    public class MetadataTests
    {
        [TestMethod]
        public void ReadsStorageColumns()
        {
            using (var db = new TestContext(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION")))
            {
                var table = new PostgreSqlEfStorageMetadataReader().Read(db).Single(t => t.Name == "TestEntity");
                Assert.AreEqual("rock_compatibility", table.Schema);
                CollectionAssert.AreEqual(new[] { "Id" }, table.PrimaryKey.ToArray());
                Assert.IsTrue(table.Columns.Single(c => c.Name == "Id").Identity);
                Assert.AreEqual(typeof(Guid), table.Columns.Single(c => c.Name == "Guid").ClrType);
                Assert.AreEqual((int?)100, table.Columns.Single(c => c.Name == "Name").MaxLength);
                Assert.AreEqual((int?)18, table.Columns.Single(c => c.Name == "Amount").Precision);
                Assert.AreEqual((int?)4, table.Columns.Single(c => c.Name == "Amount").Scale);
                StringAssert.Contains(new PostgreSqlSchemaGenerator().CreateTable(table), "numeric(18,4)");
            }
        }

        [TestMethod]
        public void ManifestPreservesReviewedDefault()
        {
            using (var db = new TestContext(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION")))
            {
                var manifest = new PostgreSqlEfRelationshipReader().ReadManifest(db, new Version(21,0,3),
                    (schema, table, column) => table == "TestEntity" && column == "Amount"
                        ? Tuple.Create("0", (string)null) : null);
                var table = manifest.Tables.Single(t => t.Name == "TestEntity");
                Assert.AreEqual("0", table.Columns.Single(c => c.Name == "Amount").DefaultExpression);
                StringAssert.Contains(new PostgreSqlSchemaGenerator().CreateTable(table), "DEFAULT 0");
            }
        }

        [TestMethod]
        public void RejectsInvalidReviewedExpressions()
        {
            using (var db = new TestContext(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION")))
            {
                var reader = new PostgreSqlEfStorageMetadataReader();
                Assert.ThrowsException<InvalidOperationException>(() => reader.Read(db,
                    (schema, table, column) => column == "Id" ? Tuple.Create("1", (string)null) : null));
                Assert.ThrowsException<InvalidOperationException>(() => reader.Read(db,
                    (schema, table, column) => column == "Amount" ? Tuple.Create(" ", (string)null) : null));
                Assert.ThrowsException<InvalidOperationException>(() => reader.Read(db,
                    (schema, table, column) => column == "Amount" ? Tuple.Create((string)null, "1") : null));
            }
        }

        [TestMethod]
        public void ReadsRequiredCascadeRelationship()
        {
            using (var db = new MetadataContext(Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION")))
            {
                var sql = new PostgreSqlEfRelationshipReader().ReadForeignKeyStatements(db).Single();
                StringAssert.Contains(sql, "\"rock_metadata\".\"Child\"");
                StringAssert.Contains(sql, "FOREIGN KEY (\"ParentId\")");
                StringAssert.Contains(sql, "REFERENCES \"rock_metadata\".\"Parent\" (\"Id\")");
                StringAssert.Contains(sql, "ON DELETE CASCADE");
            }
        }
    }
}
