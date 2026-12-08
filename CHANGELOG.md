# Changelog

Legend: ⚠️ breaking change, 🐛 bug fix, 🔒 security.

## 5.0.0

- 2026-12-08:

### Platform

- ⚠️ upgraded to .NET 11 and updated all packages (Npgsql 11, Fusi.Api.Auth 8, Fusi.Cli.Auth 8, Fusi.Tools 10, Spectre.Console 0.57...).
- shared build properties (target framework, nullable, version, metadata) moved into `Directory.Build.props`.
- migrated to CsvHelper 34, whose API is fully changed (`CsvReader.Create` / `CsvWriter.Create` with options objects).
- replaced the `Crc32.NET` package with `System.IO.Hashing` (`ContentHash` in `SimpleBlob.Core`). Hashes are the same CRC-32 (IEEE) values, so existing stored hashes remain valid.
- added xUnit v3 tests (Microsoft Testing Platform) for all the libraries and the CLI: `SimpleBlob.Core.Test`, `SimpleBlob.Sql.Test`, `SimpleBlob.PgSql.Test` (rewritten; DB tests are skipped when PostgreSQL is not reachable), `SimpleBlob.Api.Models.Test`, `SimpleBlob.Cli.Test`.
- CI: release workflow updated to .NET 11 (adding `osx-arm64`); new test workflow running all the tests, with a PostgreSQL service, on push and pull requests.
- `publish.ps1` updated to .NET 11 paths.

### Core and Store

- ⚠️ `ISimpleBlobStore` is fully asynchronous (`...Async` methods with `CancellationToken`), and no longer `IDisposable`:
  - `DeleteItemAsync` returns `false` when the item does not exist.
  - `SetContentAsync`, `AddPropertiesAsync` and `SetPropertiesAsync` return `false` when the target item does not exist, rather than failing.
  - `GetContentAsync` streams content from the database: the returned stream owns the database connection, so callers must dispose it.
  - added `PingAsync`.
- ⚠️ `BlobItemFilter.Properties` is now a list of `BlobItemPropertyFilter` records rather than tuples.
- `PgSqlSimpleBlobStore` uses a thread-safe `NpgsqlDataSource` (connection pooling, registered as a singleton in the API), typed parameters, and a single `UNNEST`-based statement to insert properties, within a transaction.
- property and item listings have a stable order.
- 🐛 the items query builder generated invalid SQL when filtering by user only, or by properties only (missing `WHERE`).
- 🐛 a property filter with value `*` (any value) never matched.
- 🐛 `%` and `_` in ID and property filters were treated as SQL wildcards: now only `*` and `?` are wildcards.
- 🐛 the user filter now also matches items without content.

### API

- ⚠️ the JWT signing key is no longer in `appsettings.json`: it must be supplied (e.g. via `JWT__SECUREKEY`), and must be at least 32 bytes long. The API refuses to start without it.
- ⚠️ `docker-compose.yml` requires the `SIMPLEBLOB_JWT_KEY` and `SIMPLEBLOB_ADMIN_PASSWORD` environment variables.
- ⚠️ the Docker image runs as a non-root user, and only exposes port 8080.
- ⚠️ status codes: `GET /api/contents/{id}/meta` returns 404 when the item has no content (rather than an empty object); `DELETE` endpoints return 204 (and 404 for missing items); content upload and properties add/set return 201, or 404 for missing items; `POST /api/items` returns 201.
- ⚠️ item IDs cannot contain slashes or control characters (they could not be addressed in routes).
- ⚠️ the route ID must match the ID in the body (properties) or form (content upload).
- ⚠️ file logging is disabled by default (`Auditing:File`); the old `Logging` section was replaced by `Serilog:MinimumLevel`.
- content downloads are streamed with `Content-Length`, `Last-Modified` and `ETag` headers.
- added the `/healthz` health check endpoint, including a database check.
- errors are returned as problem details.
- structured logging with Serilog: one line per request with method, path, user, client IP, status and time; write operations logged with their user; console output as text or compact JSON (`Auditing:ConsoleFormat`); optional rolling JSON files.
- configurable request body size (`Server:MaxRequestBodySize`, default 100 MB), forwarded headers from trusted proxies (`Server:ForwardedHeaders`), account lockout (`Lockout`), and JWT expiration and clock skew.
- OpenAPI document includes the Bearer security scheme.
- the data database is created when its name differs from the auth database.
- startup seeding retries on transient database failures asynchronously.
- 🔒 the rate limiter now runs after authentication, so that it partitions requests by user (and by IP for anonymous requests); rejected requests get a 429 problem details response with `Retry-After`.
- 🔒 🐛 rate limit notifications were sent to administrators for every rejected request, using a missing template: now they are throttled (`RateLimit:NotificationInterval`) and use the new `rate-limit-exceeded` template.
- 🔒 the environment dump at startup is opt-in (`DumpEnvironment`) and masks secrets (passwords, keys, tokens, connection strings).
- 🔒 the API warns at startup when a stock user has the default password outside of development.
- 🐛 CORS origins with a trailing slash never matched.
- 🐛 fixed the project path in the `Dockerfile`, which now also caches the restore layer.
- the compose script waits for the database to be healthy before starting the API.

### CLI

- rich UI with Spectre.Console: titles, progress bars with transfer speed, spinners, tables and panels; Ctrl+C cancels the running command.
- ⚠️ `--verbose` shows error details; exit codes are 0 (success), 1 (not found), 2 (error), 130 (cancelled).
- ⚠️ `delete` accepts `-y`/`--yes` (besides `-c`) to skip confirmation.
- ⚠️ `add-props` properties are optional, so that `-r` alone removes all the properties.
- BLOB store commands read credentials from `SIMPLEBLOB_USER` and `SIMPLEBLOB_PASSWORD` when not specified via options.
- `upload` checks all the files before uploading (IDs, MIME types, metadata), uploading nothing if any error is found; the dry run shows a table of the files to upload; the metadata file can set the item ID via an `id` property; upload stops at the first error.
- `download` writes into a `.part` file renamed when complete, skips items without content, and shows a summary.
- metadata separators accept `\t` (or `tab`) for tab.
- `appsettings.json` is read from the executable's directory rather than from the current directory; added `HttpTimeout` and `LogDirectory` settings.
- 🐛 the `list` MIME type filter sent the ID value.
- 🐛 `upload` ignored `--metasfx` when no other `meta` option was set.
- 🐛 `upload` did not report items not found when uploading content.
- 🐛 error responses were saved as file content when downloading.
- 🔒 item IDs are URL-escaped in requests.
- 🔒 `download` sanitizes IDs into file paths, so that no ID can write outside of the output directory.
- 🔒 user data is escaped in console markup.
- 🔒 removed a password from the CLI launch settings.

## 4.0.0

- 2025-01-12:
  - ⚠️ upgraded to .NET 9.
  - replaced Swagger with Scalar.

## 3.1.0

- 2024-08-04: updated packages and removed identity artifacts.

## 3.0.2

- 2024-05-13: updated packages.

## 3.0.1

- 2024-02-22: fix to upload command metadata.

## 3.0.0

- 2024-02-22:
  - upgraded to .NET 8.
  - updated packages.
  - better error handling in CLI.

## 2.0.6

- 2023-07-01: default `meta` option to empty in upload command.

## 2.0.5

- 2023-06-28: updated packages.
- 2023-03-31: added `--noext` to upload command.
- 2023-03-30: updated packages.
- 2023-01-25: added `-r` option to list command.

## 2.0.4

- 2023-01-16:
  - updated backend packages.
  - refactored CLI moving auth commands into new `Fusi.Cli.Auth` library.

## 2.0.3

- 2023-01-09:
  - updated packages.
  - refactored CLI infrastructure.
- 2022-12-08: updated to .NET 7.
- 2022-07-01: added page count limit in download command.
- 2022-06-24: updated packages.

## 2.0.2

- 2022-06-15: updated packages. Ensured DateTime has kind when writing it (see [here](https://stackoverflow.com/questions/69961449/net6-and-datetime-problem-cannot-write-datetime-with-kind-utc-to-postgresql-ty)).

## 2.0.1

- 2022-04-22: added update-user, upgraded packages, set confirmed email in add-user, added options for metadata filename building in upload.
- 2022-04-21: fixed metadata extension in upload command.

## 2.0.0

- 2022-04-18: updated packages.
- 2021-11-09: migrated to .NET 6.
