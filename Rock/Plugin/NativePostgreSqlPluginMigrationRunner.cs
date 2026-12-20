// <copyright>
// Copyright by the Spark Development Network
//
// Licensed under the Rock Community License (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.rockrms.com/license
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// </copyright>
//
using System;
using System.Data.Common;
using System.Reflection;
using Rock.Data;
using Rock.Data.Database.PostgreSql;

namespace Rock.Plugin
{
    /// <summary>
    /// Native migration entry point for reviewed plug-in migrations. Not wired to
    /// production startup until the PostgreSQL baseline and runtime are certified.
    /// </summary>
    internal static class NativePostgreSqlPluginMigrationRunner
    {
        // The caller must validate the core baseline, import legacy PluginMigration
        // history and reject duplicate migration numbers before handing us types.
        internal static bool Apply( DbConnection connection, Type migrationType, Version rockVersion, TimeSpan lockTimeout )
        {
            if ( migrationType == null ) throw new ArgumentNullException( nameof( migrationType ) );
            if ( rockVersion == null ) throw new ArgumentNullException( nameof( rockVersion ) );
            if ( !typeof( Migration ).IsAssignableFrom( migrationType ) || migrationType.IsAbstract || migrationType.ContainsGenericParameters )
                throw new ArgumentException( "A concrete Rock plug-in migration type is required.", nameof( migrationType ) );

            var number = migrationType.GetCustomAttribute<MigrationNumberAttribute>();
            if ( number == null || number.Number <= 0 || !Version.TryParse( number.MinimumRockVersion, out var minimum ) )
                throw new InvalidOperationException( "A valid MigrationNumber attribute is required." );
            if ( minimum.CompareTo( rockVersion ) > 0 ) return false;

            return PostgreSqlPluginMigrationExecutor.Apply( connection, migrationType.Assembly.GetName().Name,
                number.Number, migrationType.Name, transaction =>
                {
                    // Already-applied records can be skipped even if their historical
                    // migration type only supports SQL Server. Pending ones fail closed.
                    if ( !migrationType.IsDefined( typeof( NativePostgreSqlMigrationAttribute ), false ) )
                        throw new NotSupportedException( "Pending plug-in migration has not been reviewed for native PostgreSQL: " + migrationType.FullName );

                    using ( MigrationExecutionScope.Begin( migrationType.FullName ) )
                    {
                        var migration = ( Migration ) Activator.CreateInstance( migrationType );
                        migration.BindPostgreSql( connection, transaction );
                        try
                        {
                            migration.Up();
                        }
                        finally
                        {
                            migration.UnbindPostgreSql();
                        }
                    }
                }, lockTimeout );
        }
    }
}
