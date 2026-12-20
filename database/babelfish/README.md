# Experimental Rock RMS Babelfish + PostGIS compatibility (phase 1)

**Not a production installation procedure.** The normal SQL Server path,
models, migration history and SQL Server baseline are unchanged. This directory
contains opt-in database probes and a scoped baseline conversion tool; no
application startup path uses it yet.

## Target and source audit

Rock-postgre source inspected at commit
`ac05c54d3c7418ae2bcb83b952cfd2f750c789ad`. The companion
[postgres-ms MSSQL profile](https://github.com/jtekelenburg/postgres-ms/tree/d339ff11ea837c74ed911d06723eacf68728d86b/postgres-ms)
pins Babelfish 6.1.0 with patched PostgreSQL 18.4. Its independent upstream
PG20 root is not a compatible substitute. Reuse that profile, its source
verification and Compass setup rather than maintaining a second Babelfish
engine. The companion `extensions/pggis` provides native PostGIS wrapper
functions (requires PostGIS in public), not a replacement TDS implementation.
The companion profile has not been built or qualified here.

| Actual Rock source | Dependency observed | Work required |
| --- | --- | --- |
| `Rock/Rock.csproj` | net472, EF 6.4.4, SqlClient 6.1.4, Microsoft.SqlServer.Types 11.0.2, DistributedLock.SqlServer | Retain provider initially, qualify both client drivers and spatial UDT serialization |
| `RockWeb/web.config` | System.Data.SqlClient EF6 provider | Keep for SQL Server and initial TDS path |
| `RockWeb/web.ConnectionStrings.config.example` | MultipleActiveResultSets=true | Turn off on Babelfish only; test nested data readers and EF lazy loading |
| `Rock/Model/Core/Location/Location.cs` | GeoPoint and GeoFence are both DbGeography; public distance in miles | Preserve EF model and API; validate conversions from server meters |
| `Rock/Model/Core/Location/LocationService.cs` | LINQ SpatialEquals in GetByGeoPoint/GetByGeoFence | Test EF translation, nulls, equality, inserts and updates |
| `Rock/Model/DbGeographyConverter.cs` | WKT via DbGeography.FromText | Test WKT/SRID round trips, polygon orientation, non-point handling |
| `database/Functions/ufnGroup_GeofencingGroupMembers.sql`, `ufnGroup_GeofencingGroups.sql`, `ufnGroup_GetGeofencingGroupNames.sql` | STIntersects on geography | Test actual group membership result sets and boundary semantics against SQL Server |
| `Rock/Data/SqlMigrationRunner.cs` | Microsoft.Data.SqlClient, sp_getapplock / sp_releaseapplock, transactional migration history, master DB creation | Verify session lock contention, rollback, catalog behavior and baseline replay |
| `Rock/Data/MigrationBulkLoader.cs` | SqlBulkCopy with KeepIdentity/KeepNulls/CheckConstraints; serialized geography, geometry and hierarchyid | Verify spatial UDT payloads and identities during baseline load; do not replace with PostgreSQL COPY without equivalent behavior |
| `Rock/Data/DbContext.cs` | EF bulk operations with constraints | Verify batch write, transaction, error and constraint semantics |
| `Rock.Data.Migrations/Migrations/Baseline/20131125173405-01_Schema.sql` | geography columns, two tuned spatial indexes, computed columns, procedure and function definitions | Compass analysis and selective migration conversion |

The baseline is 40,402 lines in the fetched representation. Source inventory
at the inspected commit includes 40 procedure files and 32 function files
under database/. The baseline has 2 CREATE SPATIAL INDEX statements for
dbo.Location (IX_GeoPoint and IX_GeoFence), both using GEOGRAPHY_GRID and
SQL Server tuning options. Other baseline dependencies include 1,486 lines
containing PERSISTED. These are textual indicators, not counts of supported or
unsupported objects.

## Spatial design and capability gates

Use Babelfish's existing geography type and TDS spatial implementation first.
Core PostGIS is required in the physical PostgreSQL database. Keep Rock's
existing Location IDs and spatial columns as the authoritative data; do not
create a second editable location table. Native PostGIS supports spatial
types/operations beyond the TDS layer, but do not assume casts between
Babelfish's own types and native PostGIS are lossless or accessible by every
database role.

AWS's [Babelfish spatial documentation](https://docs.aws.amazon.com/AmazonRDS/latest/AuroraUserGuide/babelfish-geospatial.html)
documents polygons from Aurora Babelfish 6.0, multipoints from 6.1, basic
spatial indexes from 6.2 (or 5.7), and no multipolygon support in the listed
TDS types. It also documents precision/validity differences. Those are
managed-service statements, not proof that the self-hosted source build
has identical behavior. Test the exact installed build. The currently pinned
6.1 profile is not assumed to support basic TDS spatial indexes; the
converter below is for a **subsequent verified index-capable target** only.
For 6.1, investigate native GiST indexing of the real physical table or a
version upgrade, with verified schema mapping, types, permissions and query
plans before approving any change. No native indexes on Rock tables are created
by this phase.

PostGIS uses longitude, latitude in ST_MakePoint; SQL Server
geography::Point uses latitude, longitude. WKT point order is longitude,
latitude. Use SRID 4326 and geography for earth distances in meters;
validate any application conversions to miles. Avoid blindly converting
spherical geofences to planar polygons. Test multipolygons, boundary
points, empty values, invalid rings, antimeridian and orientation, as well
as tolerances near geofence edges.

## Run the compatibility probes

Build and configure a fresh disposable server using the companion profile.
Install PostGIS against that exact patched PG18 installation (matching
pg_config) and its required GEOS/PROJ dependencies; use trusted releases and
the version-specific upstream build instructions. Do not load extensions
built against a different PostgreSQL major. Use trusted TLS certificates
and restricted test roles. Never supply production credentials or databases.

From the Rock repository root, use psql with a libpq service configured for
the actual physical PostgreSQL database containing Babelfish extensions
(often babelfish_db). Use a separate administrative service only for
extension installation. If Babelfish already installed PostGIS, the
installation command is idempotent.

```sh
psql -X "service=rock_babelfish_admin" -f database/babelfish/enable-postgis.sql
psql -X "service=rock_babelfish_test" -f database/babelfish/probe-postgis.sql
```

The native probe uses only temporary fixtures and rollback. It checks
coordinate order, SRID, polygon containment via intersection, outside
point, geographic meters, nearby radius search, nulls, native multipolygon
and GiST index creation, WKB round-trip. It does not test Rock EF queries.

Run TDS probes individually with a SQL Server command-line client. Prompt
for credentials securely; configure TLS flags for the chosen sqlcmd version.
Use a disposable logical database named RockTest; these probes do not load
the Rock baseline or touch Rock data.

```sh
sqlcmd -S localhost,1433 -d RockTest -U rock_test -b -i database/babelfish/probe-tds.sql
sqlcmd -S localhost,1433 -d RockTest -U rock_test -b -i database/babelfish/probe-tds-indexes.sql
sqlcmd -S localhost,1433 -d RockTest -U rock_test -b -i database/babelfish/probe-tds-multipolygon.sql
sqlcmd -S localhost,1433 -d RockTest -U rock_test -b -i database/babelfish/probe-tds-migration-lock.sql
```

A failure is a compatibility finding, not a reason to ignore an exception
or disable constraints. The first probe verifies point/polygon,
intersection, distance, WKT equality, WKB export and null behavior. Index
and multipolygon capabilities have separate probes so their absence does
not obscure the other checks. The migration lock probe tests single-session
acquire/release only; two-session contention and release-on-disconnect are
still required.

For an experimental app configuration on Babelfish only, copy the existing
web.ConnectionStrings.config.example and configure RockContext as
System.Data.SqlClient with Data Source=host,1433, Initial Catalog=RockTest,
the dedicated test principal, MultipleActiveResultSets=false, Encrypt=true,
TrustServerCertificate=false, and a secret supplied outside source control.
Check the driver and server certificate names. MARS is not supported in
AWS's documented Babelfish TDS service; do not disable MARS for normal SQL
Server installations. Do not launch Rock against a blank Babelfish
database until migration handling is qualified.

## Offline inventory and scoped index conversion

```sh
python3 "Dev Tools/babelfish/audit.py" --root . --output /tmp/rock-babelfish-audit.json
python3 -m unittest discover -s "Dev Tools/babelfish" -p "test_*.py"
```

The audit scans tracked .cs/.sql/.csproj/.config/.example UTF-8 text in the
working tree, reports line numbers and categories, never runs SQL, and
flags unreadable/undecodable files. It is heuristic and includes comments,
strings and possible false positives; not a substitute for Babelfish Compass
or runtime tests. Run the existing companion Compass profile against the
baseline, database objects and plugin SQL. Capture version-specific findings.

**Only** after the index probe succeeds on the selected target:

```sh
python3 "Dev Tools/babelfish/convert_spatial_indexes.py" \
  "Rock.Data.Migrations/Migrations/Baseline/20131125173405-01_Schema.sql" \
  /tmp/rock-babelfish-schema.sql --confirm-basic-spatial-index-support
```

This refuses unknown/partial/duplicate forms and never overwrites the
input or existing output. It removes SQL Server spatial grid tuning options
from the two known statements. It does not change the compiled migration,
run the resulting script, or fix other T-SQL incompatibilities. Do not
execute the generated baseline without the remaining compatibility work.

## Status and next gates

- Verified by source inspection: actual dependency paths above, companion
  6.1/PG18 profile and spatial index statements.
- Implemented: independent PostGIS bootstrap and rollback probes; TDS
  capability probes; tracked-source scanner and strict index converter.
- Locally tested: six Python unit tests (using the actual two index blocks
  and a temporary Git repository). No PostgreSQL, sqlcmd, .NET runtime or
  Docker installed in the test environment. No database probes executed;
  no Rock build, migrations, financial operations or application data tested.
- Next: build matching postgres-ms + PostGIS, run the probes and full
  Compass report; implement a version-aware migration mode and qualify
  SqlClient/EF6 spatial UDT round trips. Evaluate an explicit native
  read-only spatial adapter for unsupported operations; any writes and
  cross-connection transactions require consistency and recovery design.
  Test rollback, permissions, concurrency, actual geofencing queries,
  check-in and financial accounting before enabling production mode.
