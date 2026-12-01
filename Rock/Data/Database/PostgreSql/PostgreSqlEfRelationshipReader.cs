using System;
using System.Collections.Generic;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using System.Linq;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlEfRelationshipReader
    {
        internal IReadOnlyList<string> ReadForeignKeyStatements(System.Data.Entity.DbContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            var workspace = ((IObjectContextAdapter)context).ObjectContext.MetadataWorkspace;
            var generator = new PostgreSqlConstraintGenerator();
            var statements = new List<string>();
            foreach (var container in workspace.GetItems<EntityContainer>(DataSpace.SSpace))
            foreach (var association in container.BaseEntitySets.OfType<AssociationSet>())
            foreach (var constraint in association.ElementType.ReferentialConstraints)
            {
                var principal = association.AssociationSetEnds.Single(e => e.CorrespondingAssociationEndMember.Name == constraint.FromRole.Name).EntitySet;
                var dependent = association.AssociationSetEnds.Single(e => e.CorrespondingAssociationEndMember.Name == constraint.ToRole.Name).EntitySet;
                statements.Add(generator.AddForeignKey(
                    dependent.Schema ?? "dbo", dependent.Table ?? dependent.Name, association.Name,
                    constraint.ToProperties.Select(p => p.Name),
                    principal.Schema ?? "dbo", principal.Table ?? principal.Name,
                    constraint.FromProperties.Select(p => p.Name),
                    constraint.FromRole.DeleteBehavior == OperationAction.Cascade
                        ? PostgreSqlDeleteAction.Cascade : PostgreSqlDeleteAction.NoAction));
            }
            return statements;
        }
    }
}
