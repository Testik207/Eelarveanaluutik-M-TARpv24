# CSV imports

Open **CSV import** on the website to upload a file and view its progress and row errors.
The status URL can be reopened after refreshing the page.

Files use UTF-8, comma separators and a header. Maximum size: 2 MiB and 10000 data rows.
Quoted commas, quotes and multiline descriptions are supported.

| Column | Value |
| --- | --- |
| `date` | A valid date in `yyyy-MM-dd` format |
| `amount` | Positive EUR amount, decimal point, at most two decimal places |
| `type` | `Income` or `Expense`, case-insensitive |
| `description` | 1-500 characters |
| `category` | Optional existing category name, case-insensitive |

When `category` is empty or the column is absent, the user's keyword rules choose
the category. If no rule matches, that row fails with an error. An explicit category
takes precedence over rules. Categories and rules always belong to the import owner.

The [sample file](../web/public/sample-transactions.csv) uses the categories
`Toit`, `Transport` and `Palk`. Create them before importing the sample.

## API

| Request | Access | Result |
| --- | --- | --- |
| `POST /api/imports` | User, Admin | Multipart field `file`; returns `202`, import ID and `Location` |
| `GET /api/imports/{id}` | User, Admin, own imports only | Progress and up to 50 row errors |
| `GET /api/imports/pending` | Service | Up to 20 queued imports, oldest first |
| `POST /api/imports/{id}/process-batch?size=100` | Service | Processes 1-100 pending rows |

Uploading queues the rows. Processing is requested separately through the Service
endpoint. [requests.http](../requests.http) contains upload and processing examples.

`ProcessedRows` includes successful and failed rows. `ImportedRows` counts created
transactions. `Completed` means every row has been processed; `FailedRows` and
`Errors` show any rejected rows. Error row numbers include the header as row 1.

Each batch saves transactions, row states and progress in one database transaction.
Concurrent requests for the same import are serialized. Batch retries skip processed
rows, and each source row can create at most one transaction. Re-uploading a file
creates a separate import.
