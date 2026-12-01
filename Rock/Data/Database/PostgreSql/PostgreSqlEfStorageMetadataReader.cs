using System;
using System.Collections.Generic;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlEfStorageMetadataReader
    {
        internal IReadOnlyList<PostgreSqlTableDefinition> Read(System.Data.Entity.DbContext context)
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
                    if (generated == StoreGeneratedPattern.Computed)
                        throw new NotSupportedException("Computed column requires explicit conversion: " + table.Name + "." + property.Name);
                    table.Columns.Add(new PostgreSqlColumnDefinition
                    {
                        Name = property.Name,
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
