using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Text.RegularExpressions;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>Read-only structural checks against a supplied expected schema.
    /// This is not a complete baseline certification.</summary>
    internal sealed class PostgreSqlSchemaValidator
    {
        internal IReadOnlyList<string> Validate(DbTransaction transaction, IEnumerable<PostgreSqlTableDefinition> tables)
        {
            if (transaction == null) throw new ArgumentNullException(nameof(transaction));
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            var connection = transaction.Connection ?? throw new InvalidOperationException("Active transaction required.");
            var expected = tables.ToList();
            if (expected.Count == 0) throw new ArgumentException("Expected schema cannot be empty.", nameof(tables));
            var issues = new List<string>();
            foreach (var table in expected)
            {
                var label = table.Schema + "." + table.Name;
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = @"SELECT a.attname, pg_catalog.format_type(a.atttypid,a.atttypmod),
                    a.attnotnull, a.attidentity::text, a.attgenerated::text,
                    pg_catalog.pg_get_expr(d.adbin,d.adrelid),
                    pg_catalog.pg_get_serial_sequence(pg_catalog.quote_ident(n.nspname)||'.'||pg_catalog.quote_ident(c.relname),a.attname) IS NOT NULL
                    FROM pg_catalog.pg_attribute a
                    JOIN pg_catalog.pg_class c ON c.oid=a.attrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    LEFT JOIN pg_catalog.pg_attrdef d ON d.adrelid=a.attrelid AND d.adnum=a.attnum
                    WHERE n.nspname=@schema AND c.relname=@table AND c.relkind IN ('r','p')
                    AND a.attnum>0 AND NOT a.attisdropped";
                Add(command, "schema", table.Schema);
                Add(command, "table", table.Name);
                var actual = new Dictionary<string, Tuple<string,bool,string,string,string,bool>>(StringComparer.Ordinal);
                using (var reader = command.ExecuteReader())
                    while (reader.Read()) actual.Add(reader.GetString(0), Tuple.Create(reader.GetString(1),reader.GetBoolean(2),reader.GetString(3),reader.GetString(4),reader.IsDBNull(5) ? null : reader.GetString(5),reader.GetBoolean(6)));
                if (actual.Count == 0) { issues.Add(label + ": missing table or columns"); continue; }
                foreach (var column in table.Columns)
                {
                    var name = label + "." + column.Name;
                    if (!actual.TryGetValue(column.Name, out var found)) { issues.Add(name + ": missing column"); continue; }
                    var type = PostgreSqlSchemaTypeMapper.Map(column.ClrType,column.MaxLength,column.Precision,column.Scale);
                    if (Normalize(type) != Normalize(found.Item1)) issues.Add(name + ": expected " + type + ", found " + found.Item1);
                    if (found.Item2 == column.Nullable) issues.Add(name + ": nullability mismatch");
                    if (found.Item3 != (column.Identity ? "d" : "")) issues.Add(name + ": identity mismatch");
                    if (found.Item4 != (column.GeneratedExpression != null ? "s" : "")) issues.Add(name + ": generated column mismatch");
                    // Compare canonical catalog expressions exactly; equivalent SQL spellings
                    // may require explicit review rather than unsafe text normalization.
                    var expression = column.GeneratedExpression ?? column.DefaultExpression;
                    if (!column.Identity && !string.Equals(expression, found.Item5, StringComparison.Ordinal))
                        issues.Add(name + ": default/generated expression mismatch");
                    if (column.Identity && !found.Item6) issues.Add(name + ": missing owned identity sequence");
                    if (!column.Identity && found.Item6) issues.Add(name + ": unexpected owned sequence");
                    if (column.Identity && found.Item6) ValidateSequence(transaction, table, column, issues);
                }
                command.CommandText = @"SELECT a.attname FROM pg_catalog.pg_constraint p
                    JOIN pg_catalog.pg_class c ON c.oid=p.conrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    CROSS JOIN LATERAL unnest(p.conkey) WITH ORDINALITY AS k(attnum,ord)
                    JOIN pg_catalog.pg_attribute a ON a.attrelid=c.oid AND a.attnum=k.attnum
                    WHERE n.nspname=@schema AND c.relname=@table AND p.contype='p' ORDER BY k.ord";
                var keys = new List<string>();
                using (var reader = command.ExecuteReader()) while (reader.Read()) keys.Add(reader.GetString(0));
                if (!keys.SequenceEqual(table.PrimaryKey, StringComparer.Ordinal)) issues.Add(label + ": primary key mismatch");
            }
            return issues;
        }


        // The generated baseline uses default ascending, noncycling identity sequences.
        // Inspect configuration only; never consume nextval during validation.
        private static void ValidateSequence(DbTransaction transaction, PostgreSqlTableDefinition table,
            PostgreSqlColumnDefinition column, List<string> issues)
        {
            using var cmd = transaction.Connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = @"SELECT s.seqstart,s.seqincrement,s.seqmin,s.seqmax,s.seqcycle
                FROM pg_catalog.pg_sequence s
                WHERE s.seqrelid=pg_catalog.pg_get_serial_sequence(
                    pg_catalog.quote_ident(@schema)||'.'||pg_catalog.quote_ident(@table),@column)::regclass";
            Add(cmd,"schema",table.Schema);
            Add(cmd,"table",table.Name);
            Add(cmd,"column",column.Name);
            var label = table.Schema + "." + table.Name + "." + column.Name;
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) { issues.Add(label + ": missing sequence configuration"); return; }
            var type = PostgreSqlSchemaTypeMapper.Map(column.ClrType,column.MaxLength,column.Precision,column.Scale);
            long max = type == "smallint" ? short.MaxValue : type == "integer" ? int.MaxValue : long.MaxValue;
            if (reader.GetInt64(0) != 1 || reader.GetInt64(1) != 1 ||
                reader.GetInt64(2) != 1 || reader.GetInt64(3) != max || reader.GetBoolean(4))
                issues.Add(label + ": identity sequence configuration mismatch");
        }

        private static string Normalize(string type)
        {
            return Regex.Replace(type.Replace("character varying", "varchar"), @"\s+", "").ToLowerInvariant();
        }

        private static void Add(DbCommand command, string name, string value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.DbType = DbType.String;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }
    }
}
