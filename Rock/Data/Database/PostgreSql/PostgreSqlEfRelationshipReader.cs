using System;
using System.Collections.Generic;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlEfRelationshipReader
    {
        internal PostgreSqlBaselineManifest ReadManifest(System.Data.Entity.DbContext context, Version version)
        {
            var manifest = new PostgreSqlBaselineManifest(version, new PostgreSqlEfStorageMetadataReader().Read(context));
            VisitForeignKeys(context, (schema, table, name, columns, targetSchema, targetTable, targetColumns, action) =>
                manifest.RequireForeignKey(schema, table, columns, targetSchema, targetTable, targetColumns, action));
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
