using System;
using System.Collections.Generic;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlEfRelationshipReader
    {
        internal PostgreSqlBaselineManifest ReadManifest(System.Data.Entity.DbContext context, Version version,
            Func<string,string,string,Tuple<string,string>> reviewedExpressions = null)
        {
            var manifest = new PostgreSqlBaselineManifest(version, new PostgreSqlEfStorageMetadataReader().Read(context, reviewedExpressions));
            VisitForeignKeys(context, (schema, table, name, columns, targetSchema, targetTable, targetColumns, action) =>
                manifest.RequireForeignKey(schema, table, columns, targetSchema, targetTable, targetColumns, action));
            ReadIndexes(context, manifest);
            return manifest;
        }

        internal IReadOnlyList<string> ReadForeignKeyStatements(System.Data.Entity.DbContext context)
        {
            var generator = new PostgreSqlConstraintGenerator();
            var statements = new List<string>();
            VisitForeignKeys(context, (schema, table, name, columns, targetSchema, targetTable, targetColumns, action) =>
                statements.Add(generator.AddForeignKey(schema, table, name, columns, targetSchema, targetTable, targetColumns, action)));
            return statements;
        }

        private static void ReadIndexes(System.Data.Entity.DbContext context, PostgreSqlBaselineManifest manifest)
        {
            var workspace = ((IObjectContextAdapter)context).ObjectContext.MetadataWorkspace;
            foreach (var container in workspace.GetItems<EntityContainer>(DataSpace.SSpace))
            foreach (var set in container.BaseEntitySets.OfType<EntitySet>())
            {
                var entries = new List<Tuple<string,string,int,bool>>();
                foreach (var property in set.ElementType.Properties)
                foreach (var metadata in property.MetadataProperties)
                {
                    if (metadata.Name != "Index" && !metadata.Name.EndsWith(":Index", StringComparison.Ordinal))
                        continue;
                    var annotation = metadata.Value as System.Data.Entity.Infrastructure.Annotations.IndexAnnotation;
                    if (annotation == null)
                        throw new NotSupportedException("Unrecognized index metadata: " + property.Name);
                    foreach (var index in annotation.Indexes)
                    {
                        if (string.IsNullOrEmpty(index.Name))
                            throw new NotSupportedException("Unnamed index requires explicit review: " + property.Name);
                        if (index.IsClusteredConfigured && index.IsClustered)
                            throw new NotSupportedException("Clustered index requires explicit PostgreSQL review: " + index.Name);
                        entries.Add(Tuple.Create(index.Name, property.Name, index.Order, index.IsUniqueConfigured && index.IsUnique));
                    }
                }
                foreach (var group in entries.GroupBy(e => e.Item1, StringComparer.Ordinal))
                {
                    var parts = group.OrderBy(e => e.Item3).ToArray();
                    if (parts.Length > 1 && (parts.Any(e => e.Item3 < 0) ||
                        parts.Select(e => e.Item3).Distinct().Count() != parts.Length))
                        throw new NotSupportedException("Ambiguous composite index order: " + group.Key);
                    manifest.RequireIndex(string.IsNullOrEmpty(set.Schema) ? "dbo" : set.Schema,
                        string.IsNullOrEmpty(set.Table) ? set.Name : set.Table,
                        parts.Select(e => e.Item2).ToArray(), parts.Any(e => e.Item4));
                }
            }
        }

        private static void VisitForeignKeys(System.Data.Entity.DbContext context,
            Action<string,string,string,string[],string,string,string[],PostgreSqlDeleteAction> visit)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            var workspace = ((IObjectContextAdapter)context).ObjectContext.MetadataWorkspace;
            foreach (var container in workspace.GetItems<EntityContainer>(DataSpace.SSpace))
            foreach (var association in container.BaseEntitySets.OfType<AssociationSet>())
            foreach (var constraint in association.ElementType.ReferentialConstraints)
            {
                var principal = association.AssociationSetEnds.Single(e => e.CorrespondingAssociationEndMember.Name == constraint.FromRole.Name).EntitySet;
                var dependent = association.AssociationSetEnds.Single(e => e.CorrespondingAssociationEndMember.Name == constraint.ToRole.Name).EntitySet;
                visit(
                    string.IsNullOrEmpty(dependent.Schema) ? "dbo" : dependent.Schema, string.IsNullOrEmpty(dependent.Table) ? dependent.Name : dependent.Table, association.Name,
                    constraint.ToProperties.Select(p => p.Name).ToArray(),
                    string.IsNullOrEmpty(principal.Schema) ? "dbo" : principal.Schema, string.IsNullOrEmpty(principal.Table) ? principal.Name : principal.Table,
                    constraint.FromProperties.Select(p => p.Name).ToArray(),
                    constraint.FromRole.DeleteBehavior == OperationAction.Cascade
                        ? PostgreSqlDeleteAction.Cascade : PostgreSqlDeleteAction.NoAction);
            }
        }
    }
}
