using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using System.Text;
using Rock.Data;

namespace Rock.Data.Database.PostgreSql
{
    // Caller owns the initialized context and reviewed expression registry.
    // This is an explicit administrative operation, never a startup migration.
    /// <summary>Exports EF6 storage metadata for PostgreSQL migration review.</summary>
    public static class PostgreSqlRockContextInventory
    {
        // Invoke only in a dedicated administrative process, before any RockContext is initialized.
        /// <summary>Exports reviewed identity and structural inventories from the SQL Server EF model.</summary>
        public static void ExportFromSqlServer(string connectionString, string rockVersion, string outputDirectory, string reviewedExpressionPath = null)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("SQL Server connection string is required.", nameof(connectionString));
            var version = Version.Parse(rockVersion);
            var registry = reviewedExpressionPath == null ? null : LoadReviewedExpressions(reviewedExpressionPath, version);
            System.Data.Entity.Database.SetInitializer<RockContext>(null);
            using (var context = new RockContext(connectionString))
            {
                Export(context, version, outputDirectory, registry == null ? (Func<string,string,string,Tuple<string,string>>)null : registry.Resolve, registry == null ? (Action)null : registry.EnsureConsumed);
            }
        }

        // Explicit diagnostic operation; use restricted SQL Server credentials.
        /// <summary>Returns a JSON inventory of mapped storage types and pending conversion reviews.</summary>
        public static string InspectStorageModel(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("SQL Server connection string is required.", nameof(connectionString));
            System.Data.Entity.Database.SetInitializer<RockContext>(null);
            using (var context = new RockContext(connectionString))
            {
                var workspace = ((System.Data.Entity.Infrastructure.IObjectContextAdapter)context).ObjectContext.MetadataWorkspace;
                var tables = new JArray();
                foreach (var container in workspace.GetItems<System.Data.Entity.Core.Metadata.Edm.EntityContainer>(
                    System.Data.Entity.Core.Metadata.Edm.DataSpace.SSpace))
                foreach (var entitySet in container.BaseEntitySets)
                {
                    var set = entitySet as System.Data.Entity.Core.Metadata.Edm.EntitySet;
                    if (set == null) continue;
                    var columns = new JArray();
                    foreach (var property in set.ElementType.Properties)
                    {
                        var primitive = property.TypeUsage.EdmType as System.Data.Entity.Core.Metadata.Edm.PrimitiveType;
                        var length = ReadFacet(property, "MaxLength");
                        var precision = ReadFacet(property, "Precision");
                        var scale = ReadFacet(property, "Scale");
                        var storeType = property.TypeUsage.EdmType.Name;
                        var semanticReview = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                        {
                            "timestamp", "rowversion", "geography", "geometry", "xml",
                            "sql_variant", "hierarchyid", "money", "smallmoney",
                            "char", "nchar", "binary", "tinyint", "datetime", "smalldatetime"
                        }.Contains(storeType);
                        string candidate = null;
                        if (primitive != null)
                        {
                            try { candidate = PostgreSqlSchemaTypeMapper.Map(primitive.ClrEquivalentType, length, precision, scale); }
                            catch (NotSupportedException) { }
                            catch (ArgumentException) { }
                        }
                        var reviewReasons = new JArray();
                        if (candidate == null) reviewReasons.Add("Unsupported type mapping");
                        if (semanticReview) reviewReasons.Add("SQL Server-specific type semantics");
                        if (primitive != null && primitive.ClrEquivalentType == typeof(string))
                            reviewReasons.Add("Verify source collation, Unicode and comparison semantics");
                        if (property.ConcurrencyMode == System.Data.Entity.Core.Metadata.Edm.ConcurrencyMode.Fixed)
                            reviewReasons.Add("Verify optimistic concurrency behavior");
                        if (property.StoreGeneratedPattern == System.Data.Entity.Core.Metadata.Edm.StoreGeneratedPattern.Computed)
                            reviewReasons.Add("Review store-generated expression or concurrency token");
                        columns.Add(new JObject
                        {
                            ["name"] = property.Name,
                            ["storeType"] = storeType,
                            ["maxLength"] = length,
                            ["precision"] = precision,
                            ["scale"] = scale,
                            ["nullable"] = property.Nullable,
                            ["candidatePostgreSqlType"] = candidate,
                            ["requiresTypeReview"] = candidate == null || semanticReview || (primitive != null && primitive.ClrEquivalentType == typeof(string)),
                            ["concurrencyMode"] = property.ConcurrencyMode.ToString(),
                            ["reviewReasons"] = reviewReasons,
                            ["storeGeneratedPattern"] = property.StoreGeneratedPattern.ToString(),
                            ["requiresComputedReview"] = property.StoreGeneratedPattern ==
                                System.Data.Entity.Core.Metadata.Edm.StoreGeneratedPattern.Computed
                        });
                    }
                    tables.Add(new JObject
                    {
                        ["schema"] = string.IsNullOrEmpty(set.Schema) ? "dbo" : set.Schema,
                        ["table"] = string.IsNullOrEmpty(set.Table) ? set.Name : set.Table,
                        ["requiresStorageQueryReview"] = !string.IsNullOrWhiteSpace(set.DefiningQuery),
                        ["columns"] = columns
                    });
                }
                return BuildReviewReport(tables).ToString();
            }
        }

        internal static JObject BuildReviewReport(JArray tables)
        {
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            if (tables.Count == 0) throw new InvalidOperationException("No mapped storage tables found.");
            var reviewItems = new JArray();
            var distribution = new SortedDictionary<string, int>(StringComparer.Ordinal);
            int columnCount = 0;
            foreach (JObject table in tables)
            {
                if ((bool)table["requiresStorageQueryReview"])
                    reviewItems.Add(new JObject { ["schema"] = table["schema"], ["table"] = table["table"], ["reason"] = "Storage query requires review", ["status"] = "PendingReview" });
                foreach (JObject column in (JArray)table["columns"])
                {
                    columnCount++;
                    var type = (string)column["candidatePostgreSqlType"] ?? "(unsupported)";
                    int count;
                    distribution.TryGetValue(type, out count);
                    distribution[type] = count + 1;
                    if (((JArray)column["reviewReasons"]).Count > 0)
                        reviewItems.Add(new JObject
                        {
                            ["schema"] = table["schema"],
                            ["table"] = table["table"],
                            ["column"] = column["name"],
                            ["reasons"] = column["reviewReasons"],
                            ["status"] = "PendingReview"
                        });
                }
            }
            return new JObject
            {
                ["formatVersion"] = 1,
                ["tableCount"] = tables.Count,
                ["columnCount"] = columnCount,
                ["candidateTypeDistribution"] = JObject.FromObject(distribution),
                ["reviewItemCount"] = reviewItems.Count,
                ["reviewItems"] = reviewItems,
                ["baselineCertified"] = false,
                ["tables"] = tables
            };

        }

        private static int? ReadFacet(System.Data.Entity.Core.Metadata.Edm.EdmProperty property, string name)
        {
            foreach (var facet in property.TypeUsage.Facets)
                if (facet.Name == name && facet.Value != null && !facet.IsUnbounded)
                    return Convert.ToInt32(facet.Value, System.Globalization.CultureInfo.InvariantCulture);
            return null;
        }

        internal static ReviewedExpressionRegistry LoadReviewedExpressions(string path, Version version)
        {
            var root = JObject.Parse(File.ReadAllText(path), new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if ((int?)root["formatVersion"] != 1 || (string)root["rockVersion"] != version.ToString() || !(root["entries"] is JArray entries))
                throw new InvalidDataException("Invalid expression registry format or version.");
            var reviewed = new List<KeyValuePair<Tuple<string,string,string>,Tuple<string,string>>>();
            foreach (var entry in entries)
            {
                if (!(entry is JObject) || (string)entry["status"] != "Approved" ||
                    string.IsNullOrWhiteSpace((string)entry["reviewer"]) ||
                    string.IsNullOrWhiteSpace((string)entry["evidence"]))
                    throw new InvalidDataException("Expression entry requires explicit review.");
                reviewed.Add(new KeyValuePair<Tuple<string,string,string>,Tuple<string,string>>(
                    Tuple.Create((string)entry["schema"], (string)entry["table"], (string)entry["column"]),
                    Tuple.Create((string)entry["defaultExpression"], (string)entry["generatedExpression"])));
            }
            return new ReviewedExpressionRegistry(reviewed);
        }

        internal sealed class ReviewedExpressionRegistry
        {
            private readonly Func<string,string,string,Tuple<string,string>> resolver;
            private readonly HashSet<Tuple<string,string,string>> remaining;

            internal ReviewedExpressionRegistry(List<KeyValuePair<Tuple<string,string,string>,Tuple<string,string>>> entries)
            {
                resolver = PostgreSqlEfStorageMetadataReader.CreateExpressionResolver(entries);
                remaining = new HashSet<Tuple<string,string,string>>(entries.ConvertAll(e => e.Key));
            }

            internal Tuple<string,string> Resolve(string schema, string table, string column)
            {
                var result = resolver(schema, table, column);
                if (result != null) remaining.Remove(Tuple.Create(schema, table, column));
                return result;
            }

            internal void EnsureConsumed()
            {
                if (remaining.Count != 0)
                    throw new InvalidDataException("Unmatched reviewed expression entries: " + remaining.Count + ": " +
                        string.Join(", ", remaining.Select(key => key.Item1 + "." + key.Item2 + "." + key.Item3)
                            .OrderBy(name => name, StringComparer.Ordinal)));
            }
        }

        internal static void Export(RockContext context, Version version, string outputDirectory,
            Func<string,string,string,Tuple<string,string>> reviewedExpressions = null, Action validateRegistry = null)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (version == null) throw new ArgumentNullException(nameof(version));
            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new ArgumentException("Output directory is required.", nameof(outputDirectory));

            var manifest = new PostgreSqlEfRelationshipReader().ReadManifest(context, version, reviewedExpressions);
            validateRegistry?.Invoke();
            var identities = manifest.ExportIdentityInventory();
            var structure = manifest.ExportStructuralInventory();
            var directory = Path.GetFullPath(outputDirectory);
            Directory.CreateDirectory(directory);
            var encoding = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(directory, "RockEfInventory.json"), identities, encoding);
            File.WriteAllText(Path.Combine(directory, "RockEfStructuralInventory.json"), structure, encoding);
        }
    }
}
