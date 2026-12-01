using System;
using System.Data.Entity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Rock.PostgreSql.Compatibility
{
    public sealed class PostgreSqlConfiguration : DbConfiguration
    {
        public PostgreSqlConfiguration()
        {
            SetProviderFactory("Npgsql", NpgsqlFactory.Instance);
            SetProviderServices("Npgsql", NpgsqlServices.Instance);
        }
    }

    public class TestEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public Guid Guid { get; set; }
        [MaxLength(100)]
        public string Name { get; set; }
        public decimal Amount { get; set; }
        public bool Active { get; set; }
        public byte[] Payload { get; set; }
    }

    [DbConfigurationType(typeof(PostgreSqlConfiguration))]
    public class TestContext : DbContext
    {
        static TestContext() { Database.SetInitializer<TestContext>(null); }
        public TestContext(string cs) : base(new NpgsqlConnection(cs), true) { }
        public DbSet<TestEntity> Entities { get; set; }
        protected override void OnModelCreating(DbModelBuilder builder)
        {
            builder.HasDefaultSchema("rock_compatibility");
            builder.Entity<TestEntity>().ToTable("TestEntity");
            builder.Entity<TestEntity>().Property(x => x.Amount).HasPrecision(18, 4);
        }
    }

    [TestClass]
    public class EfCompatibilityTests
    {
        [TestMethod]
        public void CrudLinqAndRollback()
        {
            var cs = Environment.GetEnvironmentVariable("ROCK_POSTGRES_TEST_CONNECTION");
            Assert.IsFalse(string.IsNullOrWhiteSpace(cs));
            var guid = Guid.NewGuid();
            using (var db = new TestContext(cs))
            using (var tx = db.Database.BeginTransaction())
            {
                var entity = new TestEntity { Guid = guid, Name = "Rock", Amount = 123.4567m, Active = true, Payload = new byte[] { 0, 255 } };
                db.Entities.Add(entity);
                db.SaveChanges();
                Assert.IsTrue(entity.Id > 0);
                var read = db.Entities.AsNoTracking().Where(x => x.Active && x.Guid == guid).OrderBy(x => x.Id).Take(1).Single();
                Assert.AreEqual(entity.Amount, read.Amount);
                CollectionAssert.AreEqual(entity.Payload, read.Payload);
                entity.Name = "Updated";
                db.SaveChanges();
                Assert.AreEqual("Updated", db.Entities.AsNoTracking().Single(x => x.Id == entity.Id).Name);
                db.Entities.Remove(entity);
                db.SaveChanges();
                Assert.IsFalse(db.Entities.Any(x => x.Guid == guid));
                db.Entities.Add(new TestEntity { Guid = guid, Name = "Rollback" });
                db.SaveChanges();
                tx.Rollback();
            }
            using (var db = new TestContext(cs))
                Assert.IsFalse(db.Entities.Any(x => x.Guid == guid));
        }
    }
}
