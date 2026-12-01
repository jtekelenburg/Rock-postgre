using System;
using System.Collections.Generic;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlColumnDefinition
    {
        public string Name { get; set; }
        public Type ClrType { get; set; }
        public int? MaxLength { get; set; }
        public int? Precision { get; set; }
        public int? Scale { get; set; }
        public bool Nullable { get; set; }
        public bool Identity { get; set; }
        // Trusted, reviewed PostgreSQL SQL expressions only; never user input.
        public string DefaultExpression { get; set; }
        public string GeneratedExpression { get; set; }
    }

    internal sealed class PostgreSqlTableDefinition
    {
        public string Schema { get; set; }
        public string Name { get; set; }
        public List<PostgreSqlColumnDefinition> Columns { get; } = new List<PostgreSqlColumnDefinition>();
        public List<string> PrimaryKey { get; } = new List<string>();
    }
}
