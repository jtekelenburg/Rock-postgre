using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Rock.Data;
using Rock.Data.Database;

namespace Rock.Tests.Data.SqlMigrations;

[TestClass]
public class ProviderDispatchTests
{
    [TestMethod]
    public void DefaultsToSqlServer()
    {
        var options = new SqlMigrationRunnerOptions();
        Assert.AreEqual(RockDatabaseType.SqlServer, options.DatabaseType);
        Assert.AreEqual(0, SqlMigrationRunner.Run(options).AppliedMigrationNames.Count);
    }

    [TestMethod]
    public void PostgreSqlFailsClosedBeforeDatabaseAccess()
    {
        var options = new SqlMigrationRunnerOptions
        {
            DatabaseType = RockDatabaseType.PostgreSql,
            ConnectionString = "invalid"
        };
        Assert.ThrowsExactly<NotSupportedException>(() => SqlMigrationRunner.Run(options));
    }

    [TestMethod]
    public void UnknownProviderIsRejected()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SqlMigrationRunner.Run(
            new SqlMigrationRunnerOptions { DatabaseType = (RockDatabaseType)999 }));
    }

    [TestMethod]
    public void NullOptionsAreRejected()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => SqlMigrationRunner.Run(null));
    }

    private sealed class ProbeMigration : Migration
    {
        public override void Up() => PostgreSql("SELECT 1");
        public void RunSqlServer() => SqlServer("SELECT 1");
    }

    [TestMethod]
    public void UnboundMigrationCannotDispatch()
    {
        var migration = new ProbeMigration();
        Assert.ThrowsExactly<InvalidOperationException>(() => migration.Up());
        Assert.ThrowsExactly<InvalidOperationException>(() => migration.RunSqlServer());
        Assert.ThrowsExactly<ArgumentNullException>(() => migration.BindPostgreSql(null, null));
    }
}
