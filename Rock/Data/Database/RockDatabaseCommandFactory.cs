using System;
using System.Data.Common;

namespace Rock.Data.Database
{
    public static class RockDatabaseCommandFactory
    {
        public static DbCommand Create(DbConnection connection, string sql, DbTransaction transaction = null)
        {
            if (connection == null) throw new ArgumentNullException(nameof(connection));
            if (transaction != null && !ReferenceEquals(transaction.Connection, connection))
                throw new ArgumentException("Transaction must belong to the connection.", nameof(transaction));
            var command = connection.CreateCommand();
            try
            {
                command.CommandText = sql;
                command.Transaction = transaction;
                return command;
            }
            catch { command.Dispose(); throw; }
        }

        public static DbParameter AddParameter(DbCommand command, string name, object value, System.Data.DbType? type = null)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            if (type.HasValue) parameter.DbType = type.Value;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
            return parameter;
        }
    }
}
