# Eelarveanalüütik

A personal budget application for tracking income and expenses,
setting monthly budgets and analysing spending.

## Technologies

- C# / ASP.NET Core
- React / JavaScript
- PostgreSQL / Entity Framework Core

## Run

Requires .NET 10 SDK, Node.js 24 and PostgreSQL 17. Run these commands from the repository root.

Set up the [local database](docs/DATABASE.md) and configure the signing key using
[authentication setup](docs/AUTHENTICATION.md).

API:

```powershell
dotnet restore Eelarveanaluutik.sln
dotnet run --project src/Eelarveanaluutik.Api --launch-profile http
```

React, in a second terminal:

```powershell
cd web
npm.cmd ci
npm.cmd run dev
```

Open http://127.0.0.1:5173. The API status endpoint is http://localhost:5151/api/health.
Create an account or log in on the website. The session survives a page refresh and ends on logout or token expiry.
The website includes a monthly budget overview, transaction forms with filters and pagination, and category management.
The rules page lets you manage keyword rules and try them against a transaction description.
The CSV import page accepts uploads and shows processing progress and row errors. See [CSV imports](docs/IMPORTS.md) for the file format and processing endpoints.
Swagger is available at http://localhost:5151/swagger in Development.
Use **Authorize** to enter an access token. [requests.http](requests.http) contains API examples.
Category and transaction CRUD use the signed-in user's records. Amounts are positive EUR values with at most two decimal places; types are `Income` or `Expense`.
`GET /api/transactions` accepts `from`, `to`, `category`, `search`, `sortBy` (`date`, `amount`, `description`), `sortDirection` (`asc`, `desc`), `page` and `pageSize` (1-100). It returns `items`, `totalCount`, `page`, `pageSize` and `totalPages`.
`PUT /api/budgets/{month}` sets the expense limit for a month in `yyyy-MM` format. `GET /api/budgets/{month}/summary` returns income, expenses, balance, remaining budget and an overspending flag. Budget values are `null` until a limit is set.
`/api/category-rules` provides CRUD for the current user's keyword rules. `POST /api/category-rules/match` finds a category for a description or returns `204` if no rule matches. Matching is case-insensitive; higher priority wins, then longer keyword, then rule ID. Priorities range from 0 to 1000.

Worker, in a separate terminal:

```powershell
dotnet run --project src/Eelarveanaluutik.Worker
```

## Database

See [database setup](docs/DATABASE.md) for connection and migration commands.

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
