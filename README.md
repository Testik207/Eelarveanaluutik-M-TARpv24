# Eelarveanalüütik

A personal budget application for tracking income and expenses,
setting monthly budgets and analysing spending.

## Technologies

- C# / ASP.NET Core
- React / JavaScript
- PostgreSQL / Entity Framework Core

## Run

Requires Node.js 22.12 or Node.js 24 or newer. From the repository root on Windows:

```powershell
npm.cmd start
```

On Linux x64, use `npm start`. The launcher installs dependencies, downloads a
local .NET 10 SDK if needed, prepares PostgreSQL and tables, generates the JWT
key and Worker account, then starts the API, React and the separate Worker.
No system PostgreSQL installation, SQL Shell, Docker or administrator terminal
is needed. The first start needs internet access and may take a few minutes.

The website opens automatically. Its address and the Swagger URL are also
printed in the terminal. Keep that terminal open; **Ctrl+C** stops all services.
Busy ports are skipped automatically. Create an account on the website.

Data and generated credentials stay in the ignored `.local` folder. Repeated
starts preserve them. Each checkout has its own database; GitHub does not sync
its contents. The launcher uses a separate database from any manually configured
PostgreSQL installation and does not change that installation.

The application includes transactions, categories, keyword rules, monthly
budgets, CSV imports with live progress, saved reports, spending charts and a
next-month expense forecast.

The language selector switches the interface between Estonian, Russian and
English. The browser remembers the choice. Dates and euro amounts follow the
selected language; category names and transaction descriptions stay as entered.

[Russian user and demonstration guide](docs/USER-GUIDE-RU.md) includes a sample
CSV, expected totals and a walkthrough of the website, Swagger and project code.

## Manual setup

The single-command launcher is for local development on Windows x64 and Linux
x64. Individual services can also be started using an existing PostgreSQL server:

- [Database configuration](docs/DATABASE.md)
- [Authentication and Worker configuration](docs/AUTHENTICATION.md)
- [CSV format and API](docs/IMPORTS.md)

[requests.http](requests.http) contains API request examples. Swagger provides
endpoint descriptions and the **Authorize** button for JWT access tokens.

## Tests

```powershell
dotnet test Eelarveanaluutik.sln
```

React checks, from `web`:

```powershell
npm.cmd test
npm.cmd run lint
npm.cmd run build
```

Database integration tests run when `TEST_POSTGRES_CONNECTION` is set.
Use a separate test database with permission to create schemas.

```powershell
$env:TEST_POSTGRES_CONNECTION = "YOUR_POSTGRESQL_CONNECTION_STRING"
dotnet test Eelarveanaluutik.sln
Remove-Item Env:TEST_POSTGRES_CONNECTION
```

Launcher checks, from the repository root:

```powershell
npm.cmd run test:launcher
```
