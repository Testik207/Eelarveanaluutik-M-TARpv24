# Database setup

`npm start` prepares a private local PostgreSQL instance automatically. Its data
and generated settings are stored in `.local`, which is ignored by Git.
The commands below are only for connecting the API to a manually installed server.

Use PostgreSQL 17 on `localhost:5432`. Install it from
[postgresql.org](https://www.postgresql.org/download/windows/) and start the PostgreSQL service.
Only the API connects to the database.

## Create the database

Open SQL Shell (psql), connect to `localhost`, port `5432`, database `postgres`,
as the `postgres` user with the password chosen during installation. Run once:

```sql
CREATE ROLE eelarve_app LOGIN;
\password eelarve_app
CREATE DATABASE eelarveanaluutik OWNER eelarve_app;
```

The `\password` command asks for a new password for `eelarve_app`.

## Configure the API

From the repository root:

```powershell
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:BudgetDatabase" "Host=localhost;Port=5432;Database=eelarveanaluutik;Username=eelarve_app;Password=YOUR_PASSWORD;SSL Mode=Disable" --project src/Eelarveanaluutik.Api
dotnet ef database update --project src/Eelarveanaluutik.Api -- --environment Development
```

Replace `YOUR_PASSWORD` with the password set for `eelarve_app`.
The connection string stays in local .NET user secrets. The equivalent environment
variable is `ConnectionStrings__BudgetDatabase`. `SSL Mode=Disable` is for the local database.
Migrations are applied explicitly. Running the update command again keeps existing data.
The API status endpoint can run without a database connection.

Amounts are stored as `numeric(18,2)` in EUR. Transaction dates use `yyyy-MM-dd`.
Budgets and reports store the first day of the month. Timestamps are UTC.

Check the connection:

```powershell
dotnet run --project src/Eelarveanaluutik.Api --launch-profile http -- --check-database
```

## Sample data

To add fictional sample data in Development:

```powershell
dotnet user-secrets set "SeedDemoData" "true" --project src/Eelarveanaluutik.Api
dotnet ef database update --project src/Eelarveanaluutik.Api -- --environment Development
dotnet user-secrets remove "SeedDemoData" --project src/Eelarveanaluutik.Api
```

This adds three categories, three transactions, a budget and a Rimi category rule.
Repeated runs preserve existing records and edits. The sample user has no login password.
