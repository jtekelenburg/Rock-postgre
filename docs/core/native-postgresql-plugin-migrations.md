# Native PostgreSQL plug-in migrations (experimental)

Based on `feature/postgresql-support`. No Babelfish or SQL wire-protocol emulation.
This work is gated; do not use on a production database.

## What this adds

* Additive methods in `Rock.Plugin.Migration`: `DatabaseType`, `IsPostgreSql`, `IsSqlServer`, `SqlServer()`, `PostgreSql()`, `PostgreSqlScalar()`. Existing public SQL Server members retain their signatures and path.
* A per-migration `NativePostgreSqlMigrationAttribute` marker, not a certification of the rest of the plug-in.
* An internal explicit runner that binds a concrete migration to Npgsql's connection and transaction, checks the existing minimum Rock version, and uses the same per-assembly migration number as Rock.
* Atomic DDL/data changes and insertion into the existing `dbo."PluginMigration"` history. The existing PostgreSQL advisory lock serializes cooperating native runners. A failed history write rolls back the migration too.
* The structured EF6 table, column, primary key, foreign key and index helpers now generate native DDL on the PostgreSQL path.
* Pending unreviewed migrations fail closed. Previously imported applied records are not re-executed. History is not auto-created, and schema discrepancies cause failure.

## Example for plug-in authors

```csharp
[Rock.Plugin.MigrationNumber(3, "19.0")]
[Rock.Plugin.NativePostgreSqlMigration]
public class ExampleMigration : Rock.Plugin.Migration
{
    public override void Up()
    {
        AddTable("dbo.ExamplePlugIn", c => new
        {
            Id = c.Int(nullable: false, identity: true),
            Name = c.String(maxLength: 100)
        });
        AddPrimaryKey("dbo.ExamplePlugIn", "Id");
        AddIndex("dbo.ExamplePlugIn", "Name");
    }

    public override void Down()
    {
        DropTable("dbo.ExamplePlugIn");
    }
}
```

An existing SQL Server migration can keep its original migration number when a
reviewed PostgreSQL equivalent is added. Never change historical numbering to
force converted migrations to run again.

## Intentional limits

* Existing raw `Sql()`, `SqlScalar()` and `RockMigrationHelper` generated SQL remain T-SQL; native execution explicitly rejects them.
* Structured DDL supports `AddTable`, `AddColumn`, `AddPrimaryKey`, `AddForeignKey`, `AddIndex`, and the corresponding drop operations. The obsolete `CreateTable` retains its documented limitation: chained operations on the returned table builder are not executed. Use separate helpers.
* Pass unquoted logical names (`Example` or `dbo.Example`). Unqualified names are mapped to case-sensitive `dbo`; schemas must already exist. PostgreSQL identifiers are quoted. Table/column names over 63 UTF-8 bytes are rejected; generated index/constraint names are deterministically normalized.
* New default PK and FK names are based on canonical qualified table names. Index names are prefixed with a length-delimited table name even when a logical name is supplied, because PostgreSQL indexes share the schema namespace. Drop operations use the same naming convention. Imported plug-in constraints/indexes must be reviewed against this convention. Drop helpers do not pretend a missing object was removed.
* The PostgreSQL 15+ unique index generator uses `NULLS NOT DISTINCT` to preserve SQL Server's unique-index null behavior. Default clustered primary-key requests become logical primary keys (no physical clustering promise); clustered secondary indexes are rejected.
* Common primitive CLR types, numeric precision, identity integers, typed constants, and byte range/binary length checks are supported. Explicit store types, SQL expressions as defaults, timestamp/rowversion, fixed-length or non-Unicode facets, provider annotations, unsupported types, and unsupported operations are rejected. Required added columns need explicit typed defaults or a reviewed backfill. Date/time offsets, string lengths, collation and precision still need semantic review; this is not a universal SQL Server schema conversion.
* Do not configure or use direct `SqlConnection`, SqlClient or a second connection in a native migration. Existing migration scope guards RockContext and DbService; it cannot sandbox arbitrary plug-in code.
* Native SQL scripts are trusted, individually reviewed code. No automatic dialect translation or automatic unpacking of RockShop installation scripts. Do not include transaction control or nontransactional side effects in migrations. Runtime models, Lava, bulk operations, reports and PostGIS / pgvector mappings require separate review.
* This runner is not wired into startup or RockShop. Core native startup remains explicitly gated by `SqlMigrationRunner`. Do not bypass that gate. Validate the complete baseline, imported IDs/GUIDs and migration history (including casing and uniqueness), and all pending migration types before integration.
* The runner is for Up only; Down is not automatically invoked. Existing SQL Server startup is unchanged. An integration dispatcher needs ordered and duplicate-number validated migration discovery, compatibility checks and failure handling before enabling native startup.
* Preserve explicit identity values and existing GUIDs during data import, reseed identity sequences after migration, and ensure dbo case-sensitive table and column names match the manifest.

## Tests

The existing isolated compatibility project includes tests for stored migration
identity, separate assembly namespaces, out-of-order numbers, rollback when
migration code fails, rollback when the history insert fails, and missing history.
Run on Windows with .NET Framework 4.8 + a disposable PostgreSQL instance:

```powershell
$env:ROCK_POSTGRES_TEST_CONNECTION = 'Host=localhost;Port=5432;Database=rock_test;Username=rock;Password=...'
dotnet test tools/Rock.PostgreSql.Compatibility/Rock.PostgreSql.Compatibility.csproj --filter "FullyQualifiedName~PluginMigrationExecutorTests|FullyQualifiedName~PluginMigrationSqlGeneratorTests"
```

Tests create and remove random test schemas. Do not use a production connection.
Full Rock build, native runner integration tests and live PostgreSQL tests remain required before release.
