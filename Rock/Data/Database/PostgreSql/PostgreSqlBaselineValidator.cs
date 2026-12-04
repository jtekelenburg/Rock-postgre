using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    /// <summary>Checks a reviewed table manifest; not a complete baseline certification.</summary>
    internal static class PostgreSqlBaselineValidator
    {
        internal static IReadOnlyList<string> ValidateTables(DbTransaction transaction,
            IEnumerable<PostgreSqlTableDefinition> manifest)
        {
            if (transaction == null) throw new ArgumentNullException(nameof(transaction));
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));
            var tables = manifest.ToList();
            if (tables.Count == 0) throw new ArgumentException("A nonempty manifest is required.", nameof(manifest));
            var connection = transaction.Connection ?? throw new InvalidOperationException("Active transaction required.");
            var errors = new List<string>();
            foreach (var table in tables)
            {
                // Reuse generator validation for manifest consistency.
                new PostgreSqlSchemaGenerator().CreateTable(table);
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = @"SELECT a.attname, pg_catalog.format_type(a.atttypid,a.atttypmod),
                    a.attnotnull, a.attidentity::text, a.attgenerated::text
                    FROM pg_catalog.pg_attribute a
                    JOIN pg_catalog.pg_class c ON c.oid=a.attrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    WHERE n.nspname=@schema AND c.relname=@table
                    AND c.relkind IN ('r','p') AND a.attnum>0 AND NOT a.attisdropped";
                Add(command, "schema", table.Schema);
                Add(command, "table", table.Name);
                var actual = new Dictionary<string, Tuple<string,bool,string,string>>(StringComparer.Ordinal);
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        actual.Add(reader.GetString(0), Tuple.Create(reader.GetString(1),reader.GetBoolean(2),reader.GetString(3),reader.GetString(4)));
                var label = table.Schema + "." + table.Name;
                if (actual.Count == 0) { errors.Add(label + ": missing table"); continue; }
                foreach (var column in table.Columns)
                {
                    if (!actual.TryGetValue(column.Name, out var found))
                    { errors.Add(label + "." + column.Name + ": missing column"); continue; }
                    var expected = PostgreSqlSchemaTypeMapper.Map(column.ClrType,column.MaxLength,column.Precision,column.Scale);
                    if (expected.StartsWith("varchar(", StringComparison.Ordinal))
                        expected = "character varying" + expected.Substring(7);
                    if (found.Item1 != expected || found.Item2 != !column.Nullable
                        || found.Item3 != (column.Identity ? "d" : "")
                        || found.Item4 != (column.GeneratedExpression != null ? "s" : ""))
                        errors.Add(label + "." + column.Name + ": column definition mismatch");
                }
                command.CommandText = @"SELECT a.attname FROM pg_catalog.pg_constraint k
                    JOIN pg_catalog.pg_class c ON c.oid=k.conrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    CROSS JOIN LATERAL unnest(k.conkey) WITH ORDINALITY AS x(attnum,ord)
                    JOIN pg_catalog.pg_attribute a ON a.attrelid=c.oid AND a.attnum=x.attnum
                    WHERE k.contype='p' AND n.nspname=@schema AND c.relname=@table ORDER BY x.ord";
                var keys = new List<string>();
                using (var reader = command.ExecuteReader())
                    while (reader.Read()) keys.Add(reader.GetString(0));
                if (!keys.SequenceEqual(table.PrimaryKey, StringComparer.Ordinal))
                    errors.Add(label + ": primary key mismatch");
            }
            return errors;
        }

        private static void Add(DbCommand command, string name, string value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }
    }
}
