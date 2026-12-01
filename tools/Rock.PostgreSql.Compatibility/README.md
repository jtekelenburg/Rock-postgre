# PostgreSQL compatibility spike

Isolated experimental test project for Rock's .NET Framework 4.7.2 and EF6 6.4.4 stack. The legacy Npgsql pin is for compatibility investigation only, not production use.

On Windows with the .NET Framework 4.7.2 targeting pack and .NET SDK installed, provision a disposable PostgreSQL 17 database and set ROCK_POSTGRES_TEST_CONNECTION to its connection string. Do not commit credentials.

Run from this directory:

    dotnet test

The initial test verifies driver connectivity and server version only. EF registration, CRUD, LINQ, migrations, transactions and security/dependency assessment are pending. No production Rock project references are changed.
