using System;
using System.Reflection;
using System.IO;
using Rock.Data.Database.PostgreSql;

internal static class Program
{
    private static int Diagnostics()
    {
        Console.WriteLine("CLR: " + Environment.Version);
        Console.WriteLine("64-bit process: " + Environment.Is64BitProcess);
        var failed = false;
        foreach (var name in new[] { "Rock", "EntityFramework", "EntityFramework.SqlServer", "Newtonsoft.Json" })
        {
            try
            {
                var assembly = Assembly.Load(name);
                Console.WriteLine("Loaded: " + assembly.FullName);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Dependency failed: " + name + " (" + ex.GetType().Name + ")");
                failed = true;
            }
        }
        try
        {
            var factory = System.Data.Common.DbProviderFactories.GetFactory("System.Data.SqlClient");
            using (var connection = factory.CreateConnection())
            {
                if (connection == null || connection.State != System.Data.ConnectionState.Closed)
                    throw new InvalidOperationException("Expected a closed SQL Server connection.");
                Console.WriteLine("SQL Server factory: " + factory.GetType().FullName);
            }
            var services = System.Data.Entity.DbConfiguration.DependencyResolver.GetService(
                typeof(System.Data.Entity.Core.Common.DbProviderServices), "System.Data.SqlClient");
            if (services == null)
                throw new InvalidOperationException("EF6 SQL Server provider services are missing.");
            Console.WriteLine("EF6 provider: " + services.GetType().FullName);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Provider initialization failed: " + ex.GetType().FullName);
            failed = true;
        }
        return failed ? 1 : 0;
    }

    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--diagnostics")
            return Diagnostics();
        if ((args.Length < 2 || args.Length > 3) || args[0] == "--help")
        {
            Console.WriteLine("Usage: Rock.PostgreSql.Inventory <rock-version> <output-directory> [reviewed-expressions.json]");
            Console.WriteLine("Usage: Rock.PostgreSql.Inventory --inspect-model <output-file>");
            Console.WriteLine("Use --diagnostics to check managed dependency loading without a database connection.");
            Console.WriteLine("Set ROCK_SQLSERVER_INVENTORY_CONNECTION to a restricted SQL Server connection string.");
            return args.Length == 1 && args[0] == "--help" ? 0 : 2;
        }

        var connection = Environment.GetEnvironmentVariable("ROCK_SQLSERVER_INVENTORY_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection))
        {
            Console.Error.WriteLine("Missing ROCK_SQLSERVER_INVENTORY_CONNECTION.");
            return 2;
        }

        try
        {
            if (args[0] == "--inspect-model")
            {
                if (args.Length != 2) return 2;
                var json = PostgreSqlRockContextInventory.InspectStorageModel(connection);
                File.WriteAllText(Path.GetFullPath(args[1]), json, new System.Text.UTF8Encoding(false));
                Console.WriteLine("Raw EF storage model exported.");
                return 0;
            }
            PostgreSqlRockContextInventory.ExportFromSqlServer(connection, args[0], args[1], args.Length == 3 ? args[2] : null);
            Console.WriteLine("EF metadata inventory exported. Baseline certification is not implied.");
            return 0;
        }
        catch (Exception ex)
        {
            // Do not log connection strings or potentially sensitive provider messages.
            Console.Error.WriteLine("Inventory failed: " + ex.GetType().FullName);
            return 1;
        }
    }
}
