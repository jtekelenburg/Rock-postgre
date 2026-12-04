using System;

namespace Rock.Data.Database.PostgreSql
{
    internal sealed class PostgreSqlIdentitySequence
    {
        internal string Synchronize(string schema, string table, string column)
        {
            var dialect = new PostgreSqlDatabaseDialect();
            var qualified = dialect.QuoteIdentifier(schema) + "." + dialect.QuoteIdentifier(table);
            var field = dialect.QuoteIdentifier(column);
            Func<string, string> literal = value => "'" + value.Replace("'", "''") + "'";
            // Offline migration only; assumes ascending identity with start and minimum 1.
            return "SELECT setval(pg_get_serial_sequence(" + literal(qualified) + ", " + literal(column)
                + "), GREATEST(COALESCE(MAX(" + field + "), 1), 1), COALESCE(MAX(" + field + ") >= 1, FALSE)) FROM "
                + qualified + ";";
        }
        // Offline check only: callers must exclude concurrent writers and sequence consumers.
        internal bool IsAheadOfData(System.Data.Common.DbTransaction transaction, string schema, string table, string column)
        {
            if (transaction == null) throw new ArgumentNullException(nameof(transaction));
            var connection = transaction.Connection ?? throw new InvalidOperationException("Active transaction required.");
            var dialect = new PostgreSqlDatabaseDialect();
            var qualified = dialect.QuoteIdentifier(schema) + "." + dialect.QuoteIdentifier(table);
            using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = @"SELECT quote_ident(n.nspname)||'.'||quote_ident(c.relname), s.seqincrement,s.seqcycle,s.seqcache,s.seqmax
                FROM pg_catalog.pg_sequence s JOIN pg_catalog.pg_class c ON c.oid=s.seqrelid
                JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                WHERE s.seqrelid=pg_catalog.pg_get_serial_sequence(@table,@column)::regclass";
            var p = cmd.CreateParameter(); p.ParameterName="table"; p.Value=qualified; cmd.Parameters.Add(p);
            p=cmd.CreateParameter(); p.ParameterName="column"; p.Value=column; cmd.Parameters.Add(p);
            string sequence;
            long maximum;
            using (var reader=cmd.ExecuteReader())
            {
                if (!reader.Read()) throw new InvalidOperationException("Owned sequence not found.");
                sequence=reader.GetString(0);
                if (reader.GetInt64(1)!=1 || reader.GetBoolean(2) || reader.GetInt64(3)!=1)
                    throw new NotSupportedException("Requires ascending noncycling sequence with cache 1.");
                maximum=reader.GetInt64(4);
            }
            cmd.Parameters.Clear();
            cmd.CommandText="SELECT last_value,is_called FROM "+sequence;
            long last;
            bool called;
            using (var reader=cmd.ExecuteReader())
            {
                if (!reader.Read()) throw new InvalidOperationException("Sequence state unavailable.");
                last=reader.GetInt64(0); called=reader.GetBoolean(1);
            }
            if (called && last>=maximum) return false;
            var next=called ? checked(last+1) : last;
            cmd.CommandText="SELECT MAX("+dialect.QuoteIdentifier(column)+") FROM "+qualified;
            var value=cmd.ExecuteScalar();
            return next<=maximum && (value==DBNull.Value || next>Convert.ToInt64(value));
        }

    }
}
