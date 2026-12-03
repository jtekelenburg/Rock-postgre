using System;
using System.Data.Common;

namespace Rock.Data.Database
{
    /// <summary>
    /// Creates provider-independent database commands and parameters.
    /// </summary>
    public static class RockDatabaseCommandFactory
    {
        /// <summary>
        /// Creates a command associated with the supplied connection and optional transaction.
        /// </summary>
        /// <param name="connection">The database connection.</param>
        /// <param name="sql">The SQL command text.</param>
        /// <param name="transaction">An optional transaction belonging to the connection.</param>
        /// <returns>The configured command, which the caller must dispose.</returns>
        /// <exception cref="ArgumentNullException">The connection is null.</exception>
        /// <exception cref="ArgumentException">The transaction belongs to a different connection.</exception>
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

        /// <summary>
        /// Creates a parameter and adds it to the command.
        /// </summary>
        /// <param name="command">The command that owns the parameter.</param>
        /// <param name="name">The parameter name.</param>
        /// <param name="value">The parameter value; null is converted to DBNull.Value.</param>
        /// <param name="type">The optional explicit database type.</param>
        /// <returns>The parameter added to the command.</returns>
        /// <exception cref="ArgumentNullException">The command is null.</exception>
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
