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
using System.Collections.Generic;
using System.Data.Entity.Migrations.Model;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Data.Entity.Migrations;
using System.Text;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>
    /// Native SQL for the reviewed subset of Rock's structured EF6 plug-in migration
    /// operations. This is NOT a translator for arbitrary T-SQL or EF migrations.
    /// Target PostgreSQL 15+ (the compatibility workflow uses PostgreSQL 17).
    /// </summary>
    internal sealed class PostgreSqlPluginMigrationSqlGenerator
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding( false, true );
        private readonly PostgreSqlDatabaseDialect _dialect = new PostgreSqlDatabaseDialect();

        // EF6 exposes Operations internally. Isolate this version-sensitive bridge;
        // fail closed if a future EF provider no longer exposes the operation list.
        internal static IReadOnlyList<MigrationOperation> ReadOperations( DbMigration migration )
        {
            if ( migration == null ) throw new ArgumentNullException( nameof( migration ) );
            var property = typeof( DbMigration ).GetProperty( "Operations", BindingFlags.Instance | BindingFlags.NonPublic );
            if ( property?.GetValue( migration ) is not IEnumerable<MigrationOperation> operations )
                throw new InvalidOperationException( "Could not read EF6 migration operations." );
            var result = operations.ToArray();
            if ( result.Length == 0 ) throw new InvalidOperationException( "EF6 migration contains no operations." );
            return result;
        }

        internal IReadOnlyList<string> Generate( IEnumerable<MigrationOperation> operations )
        {
            if ( operations == null ) throw new ArgumentNullException( nameof( operations ) );
            // Materialize and validate every operation before returning executable SQL.
            return operations.Select( GenerateOne ).ToArray();
        }

        private string GenerateOne( MigrationOperation operation )
        {
            CheckOperation( operation );

            switch ( operation )
            {
                case CreateTableOperation create:
                    return CreateTable( create );
                case DropTableOperation drop:
                    if ( drop.RemovedAnnotations.Count != 0 || drop.RemovedColumnAnnotations.Count != 0 )
                        throw Unsupported( "Table annotations" );
                    return "DROP TABLE " + Table( drop.Name ) + ";";
                case AddColumnOperation add:
                    return "ALTER TABLE " + Table( add.Table ) + " ADD COLUMN " + Column( add.Column, true ) + ";";
                case DropColumnOperation dropColumn:
                    if ( dropColumn.RemovedAnnotations.Count != 0 ) throw Unsupported( "Column annotations" );
                    return "ALTER TABLE " + Table( dropColumn.Table ) + " DROP COLUMN " + Q( dropColumn.Name ) + ";";
                case AddPrimaryKeyOperation pk:
                    return "ALTER TABLE " + Table( pk.Table ) + " ADD " + PrimaryKey( pk, pk.Table ) + ";";
                case DropPrimaryKeyOperation dropPk:
                    return "ALTER TABLE " + Table( dropPk.Table ) + " DROP CONSTRAINT " + Name( PrimaryKeyName( dropPk, dropPk.Table ) ) + ";";
                case AddForeignKeyOperation fk:
                    return ForeignKey( fk );
                case DropForeignKeyOperation dropFk:
                    return "ALTER TABLE " + Table( dropFk.DependentTable ) + " DROP CONSTRAINT " + Name( ForeignKeyName( dropFk ) ) + ";";
                case CreateIndexOperation index:
                    if ( index.IsClustered ) throw Unsupported( "Clustered secondary indexes" );
                    // SQL Server unique indexes treat null keys as equal. PostgreSQL's
                    // default is different; NULLS NOT DISTINCT retains that behavior.
                    return "CREATE " + ( index.IsUnique ? "UNIQUE " : "" ) + "INDEX "
                        + Name( IndexName( index ) ) + " ON " + Table( index.Table ) + " (" + Columns( index.Columns ) + ")"
                        + ( index.IsUnique ? " NULLS NOT DISTINCT" : "" ) + ";";
                case DropIndexOperation dropIndex:
                    var table = ParseTable( dropIndex.Table );
                    return "DROP INDEX " + Q( table.Schema ) + "." + Name( IndexName( dropIndex ) ) + ";";
                default:
                    throw Unsupported( operation.GetType().Name );
            }
        }

        private static void CheckOperation( MigrationOperation operation )
        {
            if ( operation == null ) throw new ArgumentNullException( nameof( operation ) );
            if ( operation.AnonymousArguments.Count != 0 ) throw Unsupported( "Provider-specific operation arguments" );
        }

        private string CreateTable( CreateTableOperation create )
        {
            if ( create.Annotations.Count != 0 ) throw Unsupported( "Table annotations" );
            if ( create.Columns.Count == 0 ) throw new ArgumentException( "A table must contain columns." );
            if ( create.Columns.Select( c => c.Name ).Distinct( StringComparer.Ordinal ).Count() != create.Columns.Count )
                throw new ArgumentException( "Duplicate column names." );
            var definitions = create.Columns.Select( c => Column( c, false ) ).ToList();
            if ( create.PrimaryKey != null )
            {
                if ( create.PrimaryKey.Columns.Any( key => !create.Columns.Any( col => col.Name == key && col.IsNullable != true ) ) )
                    throw new ArgumentException( "Primary key references an unknown or explicitly nullable column." );
                definitions.Add( PrimaryKey( create.PrimaryKey, create.Name ) );
            }
            return "CREATE TABLE " + Table( create.Name ) + " (" + string.Join( ", ", definitions ) + ");";
        }

        private string Column( ColumnModel column, bool adding )
        {
            if ( column == null ) throw new ArgumentNullException( nameof( column ) );
            var name = Q( column.Name );
            if ( !string.IsNullOrWhiteSpace( column.StoreType ) || !string.IsNullOrWhiteSpace( column.DefaultValueSql )
                || column.IsTimestamp || column.IsFixedLength == true || column.IsUnicode == false || column.Annotations.Count != 0 )
                throw Unsupported( "Explicit store type, SQL default, rowversion, fixed-length, non-Unicode or annotated column: " + column.Name );

            var type = column.ClrType;
            if ( type == typeof( TimeSpan ) )
                throw Unsupported( "SQL Server time requires explicit PostgreSQL time/interval review" );
            if ( type != typeof( decimal ) && ( column.Precision.HasValue || column.Scale.HasValue ) )
                throw Unsupported( "Precision/scale on a non-decimal column" );
            if ( type != typeof( string ) && type != typeof( byte[] ) && column.MaxLength.HasValue )
                throw Unsupported( "Length facet on non-string/binary column" );

            // SQL Server EF6 defaults decimal to (18,2). Preserve the declared
            // facets (including defaults) instead of silently widening to numeric.
            int? precision = type == typeof( decimal ) ? (int?)( column.Precision ?? 18 ) : null;
            int? scale = type == typeof( decimal ) ? (int?)( column.Scale ?? 2 ) : null;
            var storeType = PostgreSqlSchemaTypeMapper.Map( type, column.MaxLength, precision, scale );
            if ( column.IsIdentity && ( ( type != typeof( short ) && type != typeof( int ) && type != typeof( long ) )
                || column.IsNullable == true || column.DefaultValue != null ) )
                throw Unsupported( "Identity requires a non-null short/int/long without a default" );

            if ( adding && column.IsNullable == false && !column.IsIdentity && column.DefaultValue == null )
                throw Unsupported( "Adding a required column requires an explicit typed default or a reviewed PostgreSQL backfill" );

            var result = name + " " + storeType;
            if ( column.IsIdentity ) result += " GENERATED BY DEFAULT AS IDENTITY";
            if ( column.DefaultValue != null ) result += " DEFAULT " + Literal( type, column.DefaultValue );
            if ( column.IsNullable == false || column.IsIdentity ) result += " NOT NULL";

            // Smallint has a wider range than SQL Server tinyint; keep its range.
            if ( type == typeof( byte ) )
                result += " CHECK (" + name + " BETWEEN 0 AND 255)";
            if ( type == typeof( byte[] ) && column.MaxLength.HasValue && column.MaxLength != -1 && column.MaxLength != int.MaxValue )
            {
                if ( column.MaxLength <= 0 ) throw new ArgumentOutOfRangeException( nameof( column.MaxLength ) );
                result += " CHECK (octet_length(" + name + ") <= " + column.MaxLength.Value.ToString( Invariant ) + ")";
            }
            return result;
        }

        private static string Literal( Type type, object value )
        {
            if ( value.GetType() != type ) throw Unsupported( "Default value does not match the column CLR type" );
            if ( type == typeof( bool ) ) return (bool)value ? "TRUE" : "FALSE";
            if ( type == typeof( string ) ) return StringLiteral( (string)value );
            if ( type == typeof( Guid ) ) return StringLiteral( ((Guid)value).ToString( "D" ) ) + "::uuid";
            if ( type == typeof( byte ) || type == typeof( short ) || type == typeof( int ) || type == typeof( long ) || type == typeof( decimal ) )
                return Convert.ToString( value, Invariant );
            if ( type == typeof( float ) )
            {
                var f = (float)value;
                if ( float.IsNaN( f ) || float.IsInfinity( f ) ) throw Unsupported( "Non-finite default" );
                return f.ToString( "R", Invariant );
            }
            if ( type == typeof( double ) )
            {
                var d = (double)value;
                if ( double.IsNaN( d ) || double.IsInfinity( d ) ) throw Unsupported( "Non-finite default" );
                return d.ToString( "R", Invariant );
            }
            if ( type == typeof( byte[] ) )
                return "decode('" + BitConverter.ToString( (byte[])value ).Replace( "-", "" ) + "','hex')";
            if ( type == typeof( DateTime ) )
            {
                var date = (DateTime)value;
                if ( date.Ticks % 10 != 0 ) throw Unsupported( "Sub-microsecond timestamp default" );
                return "TIMESTAMP " + StringLiteral( date.ToString( "yyyy-MM-dd HH:mm:ss.ffffff", Invariant ) );
            }
            if ( type == typeof( DateTimeOffset ) )
            {
                var date = (DateTimeOffset)value;
                if ( date.Ticks % 10 != 0 ) throw Unsupported( "Sub-microsecond timestamp default" );
                return "TIMESTAMPTZ " + StringLiteral( date.ToString( "yyyy-MM-dd HH:mm:ss.ffffff zzz", Invariant ) );
            }
            throw Unsupported( "Default for " + type.FullName );
        }

        private static string StringLiteral( string value )
        {
            if ( value.IndexOf( '\0' ) >= 0 ) throw Unsupported( "NUL in a string default" );
            Utf8.GetByteCount( value ); // Reject invalid UTF-16 rather than replacing characters.
            return "E'" + value.Replace( "\\", "\\\\" ).Replace( "'", "''" ) + "'";
        }

        private string PrimaryKey( AddPrimaryKeyOperation key, string table )
        {
            CheckOperation( key );
            return "CONSTRAINT " + Name( PrimaryKeyName( key, table ) ) + " PRIMARY KEY (" + Columns( key.Columns ) + ")";
        }

        private string PrimaryKeyName( PrimaryKeyOperation key, string table )
            => key.HasDefaultName ? "PK_" + CanonicalTable( table ) : key.Name;

        private string ForeignKey( AddForeignKeyOperation fk )
        {
            var dependent = ParseTable( fk.DependentTable );
            var principal = ParseTable( fk.PrincipalTable );
            Q( dependent.Schema ); Q( dependent.Name );
            Q( principal.Schema ); Q( principal.Name );
            var target = fk.PrincipalColumns.Count == 0 ? new[] { "Id" } : fk.PrincipalColumns.ToArray();
            Columns( fk.DependentColumns );
            Columns( target );
            return new PostgreSqlConstraintGenerator().AddForeignKey(
                dependent.Schema, dependent.Name, ForeignKeyName( fk ), fk.DependentColumns,
                principal.Schema, principal.Name, target,
                fk.CascadeDelete ? PostgreSqlDeleteAction.Cascade : PostgreSqlDeleteAction.NoAction );
        }

        private string ForeignKeyName( ForeignKeyOperation key )
        {
            if ( !key.HasDefaultName ) return key.Name;
            Columns( key.DependentColumns );
            return "FK_" + CanonicalTable( key.DependentTable ) + "_"
                + CanonicalTable( key.PrincipalTable ) + "_" + string.Join( "_", key.DependentColumns );
        }

        private string IndexName( IndexOperation index )
        {
            var table = ParseTable( index.Table );
            if ( string.IsNullOrWhiteSpace( index.Name ) || ( index.HasDefaultName && index.Columns.Count == 0 ) )
                throw new ArgumentException( "Index requires a logical name or columns." );
            // SQL Server index names are table-local; PostgreSQL names are schema-local.
            // Prefix with a length-delimited table name so differently named tables
            // cannot accidentally resolve to the same physical index name.
            return "IX_" + table.Name.Length.ToString( Invariant ) + "_" + table.Name + "_" + index.Name;
        }

        private string Columns( IEnumerable<string> columns )
        {
            if ( columns == null ) throw new ArgumentNullException( nameof( columns ) );
            var names = columns.ToArray();
            if ( names.Length == 0 || names.Distinct( StringComparer.Ordinal ).Count() != names.Length )
                throw new ArgumentException( "Expected nonempty distinct columns." );
            return string.Join( ", ", names.Select( Q ) );
        }

        private static (string Schema, string Name) ParseTable( string name )
        {
            if ( string.IsNullOrWhiteSpace( name ) || name.IndexOfAny( new[] { '[', ']', '"' } ) >= 0 )
                throw Unsupported( "Provide an unquoted logical table name or schema.table" );
            var parts = name.Split( '.' );
            if ( parts.Length > 2 || parts.Any( string.IsNullOrWhiteSpace ) )
                throw Unsupported( "Cross-database or malformed table name" );
            return parts.Length == 1 ? ("dbo", parts[0]) : (parts[0], parts[1]);
        }

        private string CanonicalTable( string name )
        {
            var table = ParseTable( name );
            Q( table.Schema );
            Q( table.Name );
            return table.Schema + "." + table.Name;
        }

        private string Table( string name )
        {
            var table = ParseTable( name );
            return Q( table.Schema ) + "." + Q( table.Name );
        }

        private string Name( string name ) => Q( PostgreSqlIdentifierNormalizer.NormalizeGeneratedName( name ) );

        private string Q( string identifier )
        {
            if ( string.IsNullOrWhiteSpace( identifier ) || identifier.IndexOf( '\0' ) >= 0 || Utf8.GetByteCount( identifier ) > 63 )
                throw new ArgumentException( "Invalid or overlong PostgreSQL identifier: " + identifier );
            return _dialect.QuoteIdentifier( identifier );
        }

        private static NotSupportedException Unsupported( string feature )
            => new NotSupportedException( feature + " requires explicit reviewed native PostgreSQL DDL." );
    }
}
