using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlSchemaManager
    {
        internal void Deploy(DbConnection connection, IEnumerable<string> statements)
        {
            if (connection == null) throw new ArgumentNullException(nameof(connection));
            if (statements == null) throw new ArgumentNullException(nameof(statements));
            if (connection.State != ConnectionState.Open) throw new InvalidOperationException("Open connection required.");
            using (var transaction = connection.BeginTransaction())
            {
                foreach (var sql in statements)
                {
                    if (string.IsNullOrWhiteSpace(sql)) throw new ArgumentException("Empty DDL statement.");
                    using (var command = connection.CreateCommand())
                    {
                        command.Transaction = transaction;
                        command.CommandText = sql;
                        command.ExecuteNonQuery();
                    }
                }
                transaction.Commit();
            }
        }
    }
}
