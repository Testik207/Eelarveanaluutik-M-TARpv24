# Authentication

With `npm start`, the JWT key and Service account are generated automatically,
saved in `.local/settings.json` and reused on later starts. The Worker runs as a
separate process and calls the API. No admin account is needed for this local setup.

The instructions below are for starting services separately.

Configure a private JWT signing key before starting the API:

```powershell
$jwtKey = node -e "console.log(require('node:crypto').randomBytes(32).toString('base64'))"
dotnet user-secrets set "Jwt:SigningKey" "$jwtKey" --project src/Eelarveanaluutik.Api
```

`Jwt__SigningKey` is the equivalent environment variable. Tokens last 60 minutes.

| Request | Access |
| --- | --- |
| `POST /api/auth/register` | Public, creates a User |
| `POST /api/auth/login` | Public |
| `GET /api/auth/me` | User, Admin, Service |
| `/api/categories` CRUD | User, Admin, own categories only |
| `/api/transactions` CRUD | User, Admin, own transactions only |
| `/api/budgets/{month}` and monthly summary | User, Admin, own budget only |
| Upload and view `/api/imports` | User, Admin, own imports only |
| `/api/imports/pending` and `process-batch` | Service |
| `POST /api/admin/accounts` | Admin, creates Admin or Service accounts |

Registration needs `email`, `displayName` and a password of 8-128 characters.
Login needs `email` and `password`. Both return an `accessToken`, `expiresAtUtc`
and a user DTO. Send the token as `Authorization: Bearer <token>`.

The React client stores the token and expiry in `sessionStorage` and verifies a
restored session through `/api/auth/me`. Logout, expiry or an API `401` clears
the session. Passwords are not stored in the browser.

## First admin account

After applying the database migration, configure the account and run:

```powershell
dotnet user-secrets set "AdminAccount:Email" "admin@example.com" --project src/Eelarveanaluutik.Api
dotnet user-secrets set "AdminAccount:DisplayName" "Admin" --project src/Eelarveanaluutik.Api
dotnet user-secrets set "AdminAccount:Password" "YOUR_ADMIN_PASSWORD" --project src/Eelarveanaluutik.Api
dotnet run --project src/Eelarveanaluutik.Api --launch-profile http -- --create-admin
dotnet user-secrets remove "AdminAccount:Password" --project src/Eelarveanaluutik.Api
```

This creates an account once and does not reset existing accounts. Log in as the
admin to create a Worker account through `POST /api/admin/accounts` with the
same fields and `"role": "Service"`.

## Worker configuration

After creating a Service account through the admin endpoint, configure its
credentials for the separate Worker:

```powershell
dotnet user-secrets set "ImportApi:Email" "YOUR_SERVICE_EMAIL" --project src/Eelarveanaluutik.Worker
dotnet user-secrets set "ImportApi:Password" "YOUR_SERVICE_PASSWORD" --project src/Eelarveanaluutik.Worker
dotnet run --project src/Eelarveanaluutik.Worker
```

The equivalent environment variables are `ImportApi__Email` and
`ImportApi__Password`. `ImportApi__BaseUrl` defaults to `http://localhost:5151/`.
