using System;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Migrations.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class MigrationValidatorTests
    {
        private static void Validate(params MigrationOperation[] operations)
        {
            PostgreSqlMigrationOperationValidator.Validate(operations);
        }

        private static ColumnModel Column(string name)
        {
            return new ColumnModel(PrimitiveTypeKind.String) { Name = name };
        }

        [TestMethod]
        public void AcceptsPortableOperations()
        {
            var table = new CreateTableOperation("dbo.Example");
            table.Columns.Add(new ColumnModel(PrimitiveTypeKind.Int32) { Name = "Id", IsIdentity = true });
            var column = Column("Name");
            column.MaxLength = 100;
            column.DefaultValue = "example";
            var index = new CreateIndexOperation { Table = "dbo.Example", Name = "IX_Name" };
            index.Columns.Add("Name");
            Validate(table, new AddColumnOperation("dbo.Example", column),
                new RenameColumnOperation("dbo.Example", "Name", "Title"),
                index, new DropIndexOperation { Table = "dbo.Example", Name = "IX_Name" });
        }

        [TestMethod]
        public void RejectsRawSql()
        {
            Assert.ThrowsException<NotSupportedException>(() => Validate(new SqlOperation("SELECT GETDATE()")));
        }

        [TestMethod]
        public void RejectsSqlServerStoreTypes()
        {
            foreach (var type in new[] { "nvarchar", " UNIQUEIDENTIFIER ", "datetime2", "rowversion", "varbinary" })
            {
                var column = Column("Value");
                column.StoreType = type;
                Assert.ThrowsException<NotSupportedException>(() => Validate(new AddColumnOperation("dbo.Example", column)));
            }
        }

        [TestMethod]
        public void RejectsSqlDefaultsInCreateTable()
        {
            var table = new CreateTableOperation("dbo.Example");
            var column = Column("Value");
            column.DefaultValueSql = "GETDATE()";
            table.Columns.Add(column);
            Assert.ThrowsException<NotSupportedException>(() => Validate(table));
        }

        [TestMethod]
        public void ChecksUtf8IdentifierLength()
        {
            Validate(new AddColumnOperation("dbo.Example", Column(new string('a', 63))));
            Validate(new AddColumnOperation("dbo.Example", Column(new string('é', 31) + "a")));
            Assert.ThrowsException<ArgumentException>(() => Validate(new AddColumnOperation("dbo.Example", Column(new string('é', 32)))));
            Assert.ThrowsException<ArgumentException>(() => Validate(new AddColumnOperation("dbo.Example", Column("bad\0name"))));
            Assert.ThrowsException<ArgumentException>(() => Validate(new CreateIndexOperation { Table = "dbo.Example", Name = new string('a', 64) }));
            Assert.ThrowsException<ArgumentException>(() => Validate(new DropIndexOperation { Table = "dbo.Example", Name = new string('a', 64) }));
        }

        [TestMethod]
        public void RejectsNullOperations()
        {
            Assert.ThrowsException<ArgumentNullException>(() => PostgreSqlMigrationOperationValidator.Validate(null));
            Assert.ThrowsException<ArgumentException>(() => Validate(new MigrationOperation[] { null }));
        }
    }
}
