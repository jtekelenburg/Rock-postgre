using System;
using System.IO;
using System.Text;
using Rock.Data;

namespace Rock.Data.Database.PostgreSql
{
    // Caller owns the initialized context and reviewed expression registry.
    // This is an explicit administrative operation, never a startup migration.
    internal static class PostgreSqlRockContextInventory
    {
        internal static void Export(RockContext context, Version version, string outputDirectory,
            Func<string,string,string,Tuple<string,string>> reviewedExpressions = null)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (version == null) throw new ArgumentNullException(nameof(version));
            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new ArgumentException("Output directory is required.", nameof(outputDirectory));

            var manifest = new PostgreSqlEfRelationshipReader().ReadManifest(context, version, reviewedExpressions);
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
