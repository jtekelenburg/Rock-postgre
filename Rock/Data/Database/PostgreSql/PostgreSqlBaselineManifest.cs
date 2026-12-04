using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    // A manifest is supplied by the baseline author, not inferred from the database being checked.
    internal sealed class PostgreSqlBaselineManifest
    {
        internal Version Version { get; }
        internal IReadOnlyList<PostgreSqlTableDefinition> Tables { get; }
        private readonly List<Func<DbTransaction, bool>> checks = new List<Func<DbTransaction, bool>>();
        private readonly List<object> constraints = new List<object>();
        private readonly List<string> descriptions = new List<string>();

        internal PostgreSqlBaselineManifest(Version version, IEnumerable<PostgreSqlTableDefinition> tables)
        {
            Version = version ?? throw new ArgumentNullException(nameof(version));
            Tables = (tables ?? throw new ArgumentNullException(nameof(tables))).ToArray();
            if (Tables.Count == 0 || Tables.Any(t => t == null || string.IsNullOrWhiteSpace(t.Schema)
                || string.IsNullOrWhiteSpace(t.Name) || t.Columns.Count == 0))
                throw new ArgumentException("Expected nonempty table definitions.", nameof(tables));
            if (Tables.GroupBy(t => new { t.Schema, t.Name }).Any(g => g.Count() > 1))
                throw new ArgumentException("Duplicate baseline tables.", nameof(tables));
        }

        internal void RequireForeignKey(string schema,string table,string[] columns,string targetSchema,
            string targetTable,string[] targetColumns,PostgreSqlDeleteAction action)
        {
            var source = (string[])columns.Clone();
            var target = (string[])targetColumns.Clone();
            constraints.Add(new { kind = "foreignKey", schema, table, columns = source,
                targetSchema, targetTable, targetColumns = target, deleteAction = action.ToString() });
            Add("Foreign key: " + schema + "." + table + "(" + string.Join(",",source) + ")",
                tx => new PostgreSqlConstraintValidator().HasForeignKey(tx,schema,table,source,targetSchema,targetTable,target,action));
        }

        internal void RequireUnique(string schema,string table,string[] columns)
        {
            var keys = (string[])columns.Clone();
            constraints.Add(new { kind = "unique", schema, table, columns = keys });
            Add("Unique: " + schema + "." + table + "(" + string.Join(",",keys) + ")",
                tx => new PostgreSqlConstraintValidator().HasUnique(tx,schema,table,keys));
        }

        internal void RequireIndex(string schema,string table,string[] columns,bool unique)
        {
            var keys = (string[])columns.Clone();
            constraints.Add(new { kind = "index", schema, table, columns = keys, unique });
            Add("Index: " + schema + "." + table + "(" + string.Join(",",keys) + ")",
                tx => new PostgreSqlConstraintValidator().HasIndex(tx,schema,table,keys,unique));
        }

        private void Add(string description,Func<DbTransaction,bool> check)
        {
            descriptions.Add(description);
            checks.Add(check);
        }

        internal string ExportStructuralInventory()
        {
            var tables = Tables.OrderBy(t => t.Schema, StringComparer.Ordinal)
                .ThenBy(t => t.Name, StringComparer.Ordinal)
                .Select(t => new
                {
                    schema = t.Schema,
                    name = t.Name,
                    primaryKey = t.PrimaryKey.ToArray(),
                    columns = t.Columns.OrderBy(c => c.Name, StringComparer.Ordinal).Select(c => new
                    {
                        name = c.Name,
                        clrType = c.ClrType.FullName,
                        maxLength = c.MaxLength,
                        precision = c.Precision,
                        scale = c.Scale,
                        nullable = c.Nullable,
                        identity = c.Identity,
                        defaultExpression = c.DefaultExpression,
                        generatedExpression = c.GeneratedExpression
                    }).ToArray()
                }).ToArray();
            return Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                formatVersion = 1,
                rockVersion = Version.ToString(),
                scope = "TablesColumnsPrimaryKeysRequiredConstraints",
                tables,
                constraints = constraints.Select(c => Newtonsoft.Json.Linq.JObject.FromObject(c))
                    .OrderBy(c => c.ToString(Newtonsoft.Json.Formatting.None), StringComparer.Ordinal).ToArray()
            }, Newtonsoft.Json.Formatting.Indented);
        }

        internal string ExportIdentityInventory()
        {
            var items = new List<object>();
            foreach (var table in Tables.OrderBy(t => t.Schema, StringComparer.Ordinal)
                .ThenBy(t => t.Name, StringComparer.Ordinal))
            {
                items.Add(new { kind = "table", identity = new[] { table.Schema, table.Name } });
                foreach (var column in table.Columns.OrderBy(c => c.Name, StringComparer.Ordinal))
                    items.Add(new { kind = "column", identity = new[] { table.Schema, table.Name, column.Name } });
            }
            return Newtonsoft.Json.JsonConvert.SerializeObject(new { formatVersion = 1, items },
                Newtonsoft.Json.Formatting.Indented);
        }

        // Structural validation only; completeness and offline sequence state require separate certification.
        internal IReadOnlyList<string> Validate(DbTransaction transaction)
        {
            var issues = new PostgreSqlSchemaValidator().Validate(transaction,Tables).ToList();
            for (var i=0;i<checks.Count;i++)
                if (!checks[i](transaction)) issues.Add(descriptions[i] + ": missing or incompatible");
            return issues;
        }
    }
}
