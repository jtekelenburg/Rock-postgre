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
using System.Data;
using System.Data.Common;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>
    /// Applies one reviewed plug-in migration and records its existing Rock
    /// PluginMigration history row in the SAME PostgreSQL transaction.
    /// The caller must validate the complete core baseline and imported history first.
    /// </summary>
    internal static class PostgreSqlPluginMigrationExecutor
    {
        internal static bool Apply( DbConnection connection, string assemblyName, int migrationNumber,
            string migrationName, Action<DbTransaction> migrate, TimeSpan lockTimeout, string historySchema = "dbo" )
        {
            if ( connection == null ) throw new ArgumentNullException( nameof( connection ) );
            if ( RockDatabaseConnectionInfo.Detect( connection ) != RockDatabaseType.PostgreSql
                || connection.State != ConnectionState.Open )
                throw new InvalidOperationException( "An open native Npgsql connection is required." );
            if ( string.IsNullOrWhiteSpace( assemblyName ) || assemblyName.Length > 512 )
                throw new ArgumentException( "Invalid assembly name.", nameof( assemblyName ) );
            if ( migrationNumber <= 0 ) throw new ArgumentOutOfRangeException( nameof( migrationNumber ) );
            if ( string.IsNullOrWhiteSpace( migrationName ) || migrationName.Length > 100 )
                throw new ArgumentException( "Invalid migration name.", nameof( migrationName ) );
            if ( migrate == null ) throw new ArgumentNullException( nameof( migrate ) );
            if ( string.IsNullOrWhiteSpace( historySchema ) || System.Text.Encoding.UTF8.GetByteCount( historySchema ) > 63 )
                throw new ArgumentException( "Invalid history schema.", nameof( historySchema ) );

            var table = new PostgreSqlDatabaseDialect().QuoteIdentifier( historySchema ) + ".\"PluginMigration\"";
            // Share the existing core migration lock. Recheck the individual number
            // under the lock so concurrent instances cannot repeat an applied migration.
            using ( var held = PostgreSqlMigrationLock.Acquire( connection, lockTimeout ) )
            using ( var transaction = connection.BeginTransaction( IsolationLevel.ReadCommitted ) )
            {
                using ( var read = CreateCommand( transaction,
                    "SELECT \"MigrationName\" FROM " + table + " WHERE \"PluginAssemblyName\"=@assembly AND \"MigrationNumber\"=@number" ) )
                {
                    Add( read, "assembly", DbType.String, assemblyName );
                    Add( read, "number", DbType.Int32, migrationNumber );
                    bool applied = false;
                    using ( var reader = read.ExecuteReader() )
                    {
                        if ( reader.Read() )
                        {
                            var storedName = reader.IsDBNull( 0 ) ? null : reader.GetString( 0 );
                            if ( reader.Read() )
                                throw new InvalidOperationException( "Duplicate plug-in migration history; reconcile imported records before continuing." );
                            if ( !string.Equals( storedName, migrationName, StringComparison.Ordinal ) )
                                throw new InvalidOperationException( "Plug-in migration history name mismatch; reconcile imported records before continuing." );
                            applied = true;
                        }
                    }
                    if ( applied )
                    {
                        transaction.Commit();
                        return false;
                    }
                }

                migrate( transaction );

                using ( var write = CreateCommand( transaction, "INSERT INTO " + table
                    + " (\"PluginAssemblyName\", \"MigrationNumber\", \"MigrationName\", \"Guid\", \"CreatedDateTime\", \"ModifiedDateTime\")"
                    + " VALUES (@assembly, @number, @name, @guid, LOCALTIMESTAMP, LOCALTIMESTAMP)" ) )
                {
                    Add( write, "assembly", DbType.String, assemblyName );
                    Add( write, "number", DbType.Int32, migrationNumber );
                    Add( write, "name", DbType.String, migrationName );
                    Add( write, "guid", DbType.Guid, Guid.NewGuid() );
                    if ( write.ExecuteNonQuery() != 1 )
                        throw new InvalidOperationException( "Expected one plug-in migration history row." );
                }

                transaction.Commit();
                return true;
            }
        }

        private static DbCommand CreateCommand( DbTransaction transaction, string sql )
        {
            var command = transaction.Connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            command.CommandTimeout = 300;
            return command;
        }

        private static void Add( DbCommand command, string name, DbType type, object value )
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.DbType = type;
            parameter.Value = value;
            command.Parameters.Add( parameter );
        }
    }
}
