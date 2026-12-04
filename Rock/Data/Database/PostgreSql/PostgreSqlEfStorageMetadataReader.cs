using System;
using System.Collections.Generic;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlEfStorageMetadataReader
    {
        // Registry keys are exact schema/table/column identifiers. SQL is trusted, reviewed input.
        internal static Func<string,string,string,Tuple<string,string>> CreateExpressionResolver(
            IEnumerable<KeyValuePair<Tuple<string,string,string>,Tuple<string,string>>> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var registry = entries.ToDictionary(e => e.Key, e => e.Value);
            foreach (var entry in registry)
            {
                if (entry.Key == null || string.IsNullOrWhiteSpace(entry.Key.Item1) ||
                    string.IsNullOrWhiteSpace(entry.Key.Item2) || string.IsNullOrWhiteSpace(entry.Key.Item3) ||
                    entry.Value == null || (entry.Value.Item1 == null && entry.Value.Item2 == null) ||
                    (entry.Value.Item1 != null && entry.Value.Item2 != null) ||
                    (entry.Value.Item1 != null && string.IsNullOrWhiteSpace(entry.Value.Item1)) ||
                    (entry.Value.Item2 != null && string.IsNullOrWhiteSpace(entry.Value.Item2)))
                    throw new ArgumentException("Invalid reviewed expression entry.", nameof(entries));
            }
            return (schema, table, column) => registry.TryGetValue(Tuple.Create(schema, table, column), out var value)
                ? value : null;
        }

        internal IReadOnlyList<PostgreSqlTableDefinition> Read(System.Data.Entity.DbContext context,
            Func<string,string,string,Tuple<string,string>> reviewedExpressions = null)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            var workspace = ((IObjectContextAdapter)context).ObjectContext.MetadataWorkspace;
            var result = new List<PostgreSqlTableDefinition>();
            foreach (var container in workspace.GetItems<EntityContainer>(DataSpace.SSpace))
            foreach (var set in container.BaseEntitySets.OfType<EntitySet>())
            {
                if (!string.IsNullOrWhiteSpace(set.DefiningQuery))
                    throw new NotSupportedException("Storage query requires manual conversion: " + set.Name);
                var table = new PostgreSqlTableDefinition
                {
                    Schema = string.IsNullOrEmpty(set.Schema) ? "dbo" : set.Schema,
                    Name = string.IsNullOrEmpty(set.Table) ? set.Name : set.Table
                };
                foreach (var property in set.ElementType.Properties)
                {
                    var primitive = property.TypeUsage.EdmType as PrimitiveType;
                    if (primitive == null) throw new NotSupportedException("Nonprimitive storage column: " + property.Name);
                    var generated = property.StoreGeneratedPattern;
                    // Resolver supplies explicitly reviewed PostgreSQL SQL, never raw SQL Server expressions.
                    var expressions = reviewedExpressions?.Invoke(table.Schema, table.Name, property.Name);
                    var defaultExpression = expressions?.Item1;
                    var generatedExpression = expressions?.Item2;
                    if ((defaultExpression != null && string.IsNullOrWhiteSpace(defaultExpression)) ||
                        (generatedExpression != null && string.IsNullOrWhiteSpace(generatedExpression)))
                        throw new InvalidOperationException("Blank reviewed expression: " + property.Name);
                    if (defaultExpression != null && generatedExpression != null)
                        throw new InvalidOperationException("Conflicting expressions: " + table.Name + "." + property.Name);
                    if (generated == StoreGeneratedPattern.Identity && expressions != null &&
                        (defaultExpression != null || generatedExpression != null))
                        throw new InvalidOperationException("Identity cannot have an explicit expression: " + property.Name);
                    if (generated != StoreGeneratedPattern.Computed && generatedExpression != null)
                        throw new InvalidOperationException("Unexpected computed expression: " + property.Name);
                    if (generated == StoreGeneratedPattern.Computed && string.IsNullOrWhiteSpace(generatedExpression))
                        throw new NotSupportedException("Computed column requires explicit conversion: " + table.Name + "." + property.Name);
                    table.Columns.Add(new PostgreSqlColumnDefinition
                    {
                        Name = property.Name,
                        DefaultExpression = defaultExpression,
                        GeneratedExpression = generatedExpression,
                        ClrType = primitive.ClrEquivalentType,
                        Nullable = property.Nullable,
                        Identity = generated == StoreGeneratedPattern.Identity,
                        MaxLength = ReadFacet(property, "MaxLength"),
                        Precision = ReadFacet(property, "Precision"),
                        Scale = ReadFacet(property, "Scale")
                    });
                }
                table.PrimaryKey.AddRange(set.ElementType.KeyMembers.Select(k => k.Name));
                result.Add(table);
            }
            return result;
        }

        private static int? ReadFacet(EdmProperty property, string name)
        {
            var facet = property.TypeUsage.Facets.FirstOrDefault(f => f.Name == name);
            if (facet == null || facet.Value == null || facet.IsUnbounded) return null;
            return Convert.ToInt32(facet.Value, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
