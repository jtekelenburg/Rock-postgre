using System;
namespace Rock.Data.Database
{
    /// <summary>
    /// Maps database provider configuration names to supported database types.
    /// </summary>
    public static class RockDatabaseConfiguration
    {
        /// <summary>
        /// Resolves a supported provider invariant name.
        /// </summary>
        /// <param name="name">The case-sensitive provider invariant name.</param>
        /// <returns>The corresponding database type.</returns>
        /// <exception cref="NotSupportedException">The provider invariant name is unsupported.</exception>
        public static RockDatabaseType FromInvariantName(string name)
        {
            switch (name)
            {
                case "System.Data.SqlClient":
                case "Microsoft.Data.SqlClient":
                    return RockDatabaseType.SqlServer;
                case "Npgsql":
                    return RockDatabaseType.PostgreSql;
                default:
                    throw new NotSupportedException("Unsupported database provider invariant.");
            }
        }
    }
}
