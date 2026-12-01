using System;

namespace Rock.Data.Database
{
    internal enum RockDatabaseError
    {
        Unknown, UniqueViolation, IntegrityViolation, ForeignKeyViolation,
        CheckViolation, NotNullViolation, Deadlock, SerializationFailure,
        StringTruncation, AuthenticationFailure
    }

    internal static class RockDatabaseExceptionClassifier
    {
        public static RockDatabaseError Classify(Exception error)
        {
            for (var current = error; current != null; current = current.InnerException)
            {
                RockDatabaseError result = RockDatabaseError.Unknown;
                if (current is System.Data.SqlClient.SqlException legacy)
                    result = FromSqlServer(legacy.Number);
                else if (current is Microsoft.Data.SqlClient.SqlException modern)
                    result = FromSqlServer(modern.Number);
                else if (current.GetType().FullName == "Npgsql.PostgresException"
                    && current.GetType().Assembly.GetName().Name == "Npgsql")
                    result = FromPostgreSql(current.GetType().GetProperty("SqlState")?.GetValue(current) as string);
                if (result != RockDatabaseError.Unknown) return result;
            }
            return RockDatabaseError.Unknown;
        }

        internal static RockDatabaseError FromSqlServer(int number)
        {
            switch (number)
            {
                case 2601: case 2627: return RockDatabaseError.UniqueViolation;
                case 547: return RockDatabaseError.IntegrityViolation;
                case 515: return RockDatabaseError.NotNullViolation;
                case 1205: return RockDatabaseError.Deadlock;
                case 3960: return RockDatabaseError.SerializationFailure;
                case 8152: case 2628: return RockDatabaseError.StringTruncation;
                case 18456: return RockDatabaseError.AuthenticationFailure;
                default: return RockDatabaseError.Unknown;
            }
        }

        internal static RockDatabaseError FromPostgreSql(string state)
        {
            switch (state)
            {
                case "23505": return RockDatabaseError.UniqueViolation;
                case "23503": return RockDatabaseError.ForeignKeyViolation;
                case "23514": return RockDatabaseError.CheckViolation;
                case "23502": return RockDatabaseError.NotNullViolation;
                case "40P01": return RockDatabaseError.Deadlock;
                case "40001": return RockDatabaseError.SerializationFailure;
                case "22001": return RockDatabaseError.StringTruncation;
                case "28P01": return RockDatabaseError.AuthenticationFailure;
                default: return RockDatabaseError.Unknown;
            }
        }
    }
}
