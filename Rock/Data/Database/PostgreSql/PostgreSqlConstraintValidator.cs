using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlConstraintValidator
    {
        // Validate the simple, nonpartial B-tree indexes emitted by the schema generator.
        internal bool HasIndex(DbTransaction tx, string schema, string table, string[] columns, bool unique)
        {
            return Match(tx, schema, table, columns, @"SELECT ARRAY(
                SELECT a.attname::text FROM unnest(i.indkey) WITH ORDINALITY k(num,ord)
                JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum=k.num ORDER BY k.ord)
                FROM pg_catalog.pg_index i
                JOIN pg_catalog.pg_class t ON t.oid=i.indrelid
                JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                JOIN pg_catalog.pg_class idx ON idx.oid=i.indexrelid
                JOIN pg_catalog.pg_am am ON am.oid=idx.relam
                WHERE n.nspname=@schema AND t.relname=@table AND i.indisvalid AND i.indisready
                AND i.indpred IS NULL AND i.indexprs IS NULL AND i.indnatts=i.indnkeyatts
                AND am.amname='btree' AND i.indisunique=@unique", c => Add(c,"unique",unique));
        }

        internal bool HasUnique(DbTransaction tx, string schema, string table, string[] columns)
        {
            return Match(tx,schema,table,columns,@"SELECT ARRAY(
                SELECT a.attname::text FROM unnest(p.conkey) WITH ORDINALITY k(num,ord)
                JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum=k.num ORDER BY k.ord)
                FROM pg_catalog.pg_constraint p JOIN pg_catalog.pg_class t ON t.oid=p.conrelid
                JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                JOIN pg_catalog.pg_index i ON i.indexrelid=p.conindid
                WHERE n.nspname=@schema AND t.relname=@table AND p.contype='u'
                AND p.convalidated AND NOT p.condeferrable AND i.indisvalid AND NOT i.indnullsnotdistinct", null);
        }

        internal bool HasForeignKey(DbTransaction tx, string schema, string table, string[] columns,
            string targetSchema, string targetTable, string[] targetColumns, PostgreSqlDeleteAction action)
        {
            if (targetColumns == null || columns == null || targetColumns.Length != columns.Length)
                throw new ArgumentException("Foreign key column counts must match.");
            var actions = new[] { "a", "r", "c", "n", "d" };
            if (!Enum.IsDefined(typeof(PostgreSqlDeleteAction), action)) throw new ArgumentOutOfRangeException(nameof(action));
            return Match(tx,schema,table,columns,@"SELECT ARRAY(
                SELECT a.attname::text FROM unnest(p.conkey) WITH ORDINALITY k(num,ord)
                JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum=k.num ORDER BY k.ord),
                ARRAY(SELECT a.attname::text FROM unnest(p.confkey) WITH ORDINALITY k(num,ord)
                JOIN pg_catalog.pg_attribute a ON a.attrelid=r.oid AND a.attnum=k.num ORDER BY k.ord)
                FROM pg_catalog.pg_constraint p JOIN pg_catalog.pg_class t ON t.oid=p.conrelid
                JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                JOIN pg_catalog.pg_class r ON r.oid=p.confrelid
                JOIN pg_catalog.pg_namespace rn ON rn.oid=r.relnamespace
                WHERE n.nspname=@schema AND t.relname=@table AND p.contype='f'
                AND rn.nspname=@targetSchema AND r.relname=@targetTable
                AND p.confdeltype::text=@action AND p.confupdtype='a' AND p.confmatchtype='s'
                AND p.convalidated AND NOT p.condeferrable", c => {
                    Add(c,"targetSchema",targetSchema); Add(c,"targetTable",targetTable);
                    Add(c,"action",actions[(int)action]);
                }, targetColumns);
        }

        private static bool Match(DbTransaction tx,string schema,string table,string[] columns,string sql,
            Action<DbCommand> configure,string[] targetColumns=null)
        {
            if (tx == null) throw new ArgumentNullException(nameof(tx));
            if (columns == null || columns.Length == 0) throw new ArgumentException("Expected columns required.",nameof(columns));
            using var cmd = (tx.Connection ?? throw new InvalidOperationException("Active transaction required.")).CreateCommand();
            cmd.Transaction=tx; cmd.CommandText=sql;
            Add(cmd,"schema",schema); Add(cmd,"table",table); configure?.Invoke(cmd);
            using var reader=cmd.ExecuteReader();
            while(reader.Read())
                if (((string[])reader.GetValue(0)).SequenceEqual(columns,StringComparer.Ordinal)
                    && (targetColumns==null || ((string[])reader.GetValue(1)).SequenceEqual(targetColumns,StringComparer.Ordinal))) return true;
            return false;
        }

        private static void Add(DbCommand cmd,string name,object value)
        {
            var p=cmd.CreateParameter(); p.ParameterName=name; p.Value=value ?? throw new ArgumentNullException(name);
            cmd.Parameters.Add(p);
        }
    }
}
