# Simple BLOB Store

- [Simple BLOB Store](#simple-blob-store)
  - [Docker](#docker)
  - [Quick Start](#quick-start)
  - [Configuration](#configuration)
    - [Logging](#logging)
    - [Health Check](#health-check)
    - [Security Settings](#security-settings)
  - [Database Schema](#database-schema)
  - [Item IDs](#item-ids)
  - [API](#api)
    - [Account](#account)
    - [Auth](#auth)
    - [Item](#item)
    - [ItemContent](#itemcontent)
    - [ItemProperty](#itemproperty)
    - [User](#user)
  - [CLI Tool](#cli-tool)
    - [Credentials](#credentials)
    - [Exit Codes](#exit-codes)
    - [List Command](#list-command)
    - [GetInfo Command](#getinfo-command)
    - [Delete Command](#delete-command)
    - [Upload Command](#upload-command)
    - [Download Command](#download-command)
    - [Add Properties Command](#add-properties-command)
    - [List Users Command](#list-users-command)
    - [Add User Command](#add-user-command)
    - [Delete User Command](#delete-user-command)
    - [Add User Roles Command](#add-user-roles-command)
    - [Delete User Roles Command](#delete-user-roles-command)
    - [Update User Command](#update-user-command)
    - [Show Settings Command](#show-settings-command)
  - [Testing](#testing)
  - [History](#history)

A very simple BLOB store with minimal dependencies. This is used internally, as a support subsystem for other projects, but can eventually be used as a standalone utility service: a file repository with restricted access, typically run as a Docker service in a remote VM, so that a team can share files in a coherent and closed corpus.

Currently the only implemented RDBMS is PostgreSQL.

Projects (all targeting .NET 11):

- `SimpleBlob.Core`: core components.
- `SimpleBlob.Sql`: shared components for SQL-based implementations.
- `SimpleBlob.PgSql`: PostgreSQL implementation.
- `SimpleBlob.Api.Models`: models used by API.
- `SimpleBlobApi`: API wrapper.
- `blob`: CLI client.
- `*.Test`: xUnit tests for the libraries and the CLI client.

## Docker

🐋 Quick Docker image build (you need to have a `buildx` container):

```bash
docker buildx create --use

docker buildx build . --platform linux/amd64,linux/arm64 -t vedph2020/simple-blob-api:5.0.0 -t vedph2020/simple-blob-api:latest --push .
```

(replace with the current version).

>Remember that when creating the image in this way you must add `--platform=$BUILDPLATFORM` to the `FROM` commands including ASP.NET Core SDK and runtime in the Dockerfile.

The image runs as a non-root user (`$APP_UID`) and listens on port 8080.

## Quick Start

1. download `docker-compose.yml` in some folder.

2. create a folder `var/db/pgsql` in the host to hold the database files. If you desire, you can change the path in the script.

3. ⚠️ set the two required secrets as environment variables (or in an `.env` file beside the compose script):
   - `SIMPLEBLOB_JWT_KEY`: the key used to sign JWT tokens. This must be a random secret of at least 32 characters, e.g. generated with `openssl rand -base64 48`.
   - `SIMPLEBLOB_ADMIN_PASSWORD`: the password for the stock admin user (`zeus`).

   The compose script refuses to start if any of them is missing.

4. run it with `docker compose up` (prefix `sudo` for Linux/MacOS).

Example (bash):

```bash
export SIMPLEBLOB_JWT_KEY="$(openssl rand -base64 48)"
export SIMPLEBLOB_ADMIN_PASSWORD="my-Str0ng-password!"
docker compose up -d
```

You can use the CLI client from project `blob`. This is for Windows, Linux, or MacOS.

If you want to test the functions, use the batch in `demo.zip`. In this case:

1. unzip the full archive with its files and folders in some folder, e.g. `blob`. For Windows you will run `demo.bat`, for Linux `demo.sh`. For MacOS, it's easier to rename `demo.sh` in `demo.command`. Also, for non-Windows OSes ensure that you have execution rights on this file (e.g. `chmod 777 ./demo.sh`).

2. place the CLI binaries under a `cli` subfolder in the `blob` folder (or whatever you named it). Here too, ensure that for non-Windows OSes you have execution rights on the `blob` file.

3. ensure that the BLOB service is running (see above for `docker-compose.yml`).

4. run the batch. This will tour you along the main functions provided by the CLI, step by step.

When you deploy the API to some server, you must change the base API URI (`ApiRootUri`) in the `appsettings.json` file of the CLI client application (located beside the CLI executable), so that it reflects the server location. You can also set it via the `APIROOTURI` environment variable. Also, on the server side:

- _ensure you set your own admin password and JWT key_ (see above). The API logs a warning at startup when a stock user still has the default password outside of the development environment.
- check the CORS allowed locations to eventually add your own.

In both cases, the easiest way to change these settings is setting them (via environment variables) in the Docker compose script.

## Configuration

The API is configured via `appsettings.json`, overridable by environment variables (use `__` as the section separator, e.g. `AUDITING__CONSOLEFORMAT`). Besides connection strings, database names, stock users, messaging and mailer settings, the most relevant sections are described below.

### Logging

Logging uses [Serilog](https://serilog.net). Each HTTP request is logged with a single line including method, path, user name, client IP, status code and elapsed time, e.g.:

```txt
[2026-12-08 19:27:09.510 +01:00 INF] Serilog.AspNetCore.RequestLoggingMiddleware: HTTP POST /api/items by zeus from 172.18.0.1 responded 201 in 24.7 ms
```

Server errors (5xx) are logged as errors, health check requests only at verbose level. Write operations (adding/deleting items, uploading contents, setting properties) are logged with their user.

- `Serilog:MinimumLevel`: minimum levels, with overrides by namespace (e.g. `SERILOG__MINIMUMLEVEL__DEFAULT=Debug`).
- `Auditing:Console` (default `true`): log to the console, i.e. to the Docker container log (`docker logs simple-blob-api`).
- `Auditing:ConsoleFormat`: `text` (default; human-readable) or `json` (compact JSON, one event per line, best for log aggregators).
- `Auditing:File` (default `false`): also log to rolling daily files in compact JSON format.
- `Auditing:FilePath` (default `logs/blob-.log`): the file path template. In the container this is `/app/logs`: mount a volume there to keep the files.
- `Auditing:RetainedFileCount` (default 31): the maximum number of log files to keep.
- `DumpEnvironment` (default `false`): when true, log all the environment variables at startup, for diagnostic purposes. Values of variables whose name suggests a secret (key, password, token, connection string...) are masked.

### Health Check

`GET /healthz` returns `Healthy` (200) when the API is running and its database is reachable, or `Unhealthy` (503). It requires no authentication and is not rate-limited, so it can be used by Docker or load balancer health checks.

### Security Settings

- `Jwt:SecureKey`: ⚠️ required JWT signing key (at least 32 bytes). It is empty in `appsettings.json`: the API refuses to start without it. Set it via `JWT__SECUREKEY` (the compose script maps it from `SIMPLEBLOB_JWT_KEY`).
- `Jwt:ExpirationMinutes` (default 180) and `Jwt:ClockSkewSeconds` (default 300): token lifetime and tolerated clock skew.
- `Lockout:MaxFailedAccessAttempts` (default 5) and `Lockout:TimeSpan` (default 5 minutes): accounts get locked out after too many failed logins.
- `RateLimit`: when not disabled (`IsDisabled`), each user (or each client IP for anonymous requests) can make at most `PermitLimit` requests in `TimeWindow`. Rejected requests get a 429 response with a `Retry-After` header. When the mailer is enabled, the addresses listed in `Mailer:Recipients` are notified, at most once per `NotificationInterval` (default 1 hour).
- `Server:MaxRequestBodySize` (default 104857600 = 100 MB): the maximum size of a request body, i.e. of an uploaded file.
- `Server:ForwardedHeaders:KnownProxies` / `KnownNetworks`: IP addresses and networks (CIDR, e.g. `172.18.0.0/16`) of trusted reverse proxies, whose `X-Forwarded-For` / `X-Forwarded-Proto` headers are honored to log the real client IP.
- `Server:UseHSTS`, `Server:UseHttpsRedirection`: enable HSTS and HTTPS redirection when the API directly serves HTTPS.
- `AllowedOrigins`: CORS origins (without trailing slash).

## Database Schema

In the current implementation, BLOBs are saved in a RDBMS. This fits the usual deployment scenario where your service has easy access to data services, but runs on a limited space host.

The schema is very simple and essentially includes just 3 tables (the auth tables come from ASP.NET Core Identity): `item` for each BLOB item metadata; `item_property` for custom metadata; `item_content` for its content. Content hashes are CRC-32 (IEEE) values.

![schema](./schema.png)

When the auth and data database names (`DatabaseNames:Auth` and `DatabaseNames:Data`) are equal, a single database is created with both schemas; otherwise, two distinct databases are created.

## Item IDs

Item IDs have up to 300 characters, and can include a separator character to represent a virtual hierarchy, like folders in a file system. The default separator used by the CLI is the pipe (`|`), e.g. `texts|latin|aeneis.txt`.

⚠️ IDs cannot contain slashes (`/` or `\`) or control characters: slashes would not be addressable in API routes. The API rejects such IDs when creating items.

When filtering items by ID, you can use the wildcards `*` (any characters, 0 or more) and `?` (any single character). Any other character, including `%` and `_`, is matched literally.

## API

The API is documented via OpenAPI at `/openapi/v1.json`, with an interactive UI at `/scalar/v1`. Errors are returned as [problem details](https://datatracker.ietf.org/doc/html/rfc9457).

### Account

`GET /api/accounts/emailexists/{email}`: Checks if the specified email address is already registered.

`GET /api/accounts/nameexists/{name}`: Checks if the specified user name is already registered.

`POST /api/accounts/register?confirmed=true`: Registers the specified user (here we use `confirmed` to avoid email confirmation).

`GET /api/accounts/resendconfirm/{email}`: Resends the confirmation email.

`GET /api/accounts/confirm`: Confirms the registration.

`POST /api/accounts/changepassword`: Changes the user's password.

`POST /api/accounts/resetpassword/request`: Requests the password reset. This generates an email message to the requester, with a special link to follow to effectively reset their password.

`GET /api/accounts/resetpassword/apply`: Resets the password using the received token.

`DELETE /api/accounts/{name}`: Deletes the user with the specified username.

### Auth

`POST /api/auth/login`: Logins the specified user.

`GET /api/auth/logout`: Logs the user out.

### Item

`GET /api/items`: Gets the items matching the specified filter (`PageNumber`, `PageSize` (1-100), `Id`, `MimeType`, `MinDateModified`, `MaxDateModified`, `MinSize`, `MaxSize`, `UserId`, `Properties`). Requires role `admin` or `browser`.

`POST /api/items`: Adds or updates the specified item. Returns 201 with the item.

`GET /api/items/{id}`: Gets the item with the specified ID (404 if not found).

`DELETE /api/items/{id}`: Deletes the item with the specified ID, with its content and properties. Returns 204, or 404 if not found.

### ItemContent

`POST /api/contents/{id}`: Uploads the BLOB item's content as a multipart form with fields `file` (the file), `id` (the item ID, equal to the one in the route), and the optional `mimeType` (when not set, the file's content type is used). Returns 201 with the content metadata, or 404 if the item does not exist.

`GET /api/contents/{id}`: Downloads the BLOB item's content, streamed from the database, with `Content-Length`, `Last-Modified` and `ETag` (the CRC-32 hash) headers. Returns 404 if the item has no content.

`GET /api/contents/{id}/meta`: Gets the BLOB item's content metadata (MIME type, size, hash, user, date). Returns 404 if the item has no content.

### ItemProperty

`GET /api/properties/{id}`: Gets the properties of the item with the specified ID.

`DELETE /api/properties/{id}`: Deletes all the properties of the BLOB item with the specified ID. Returns 204.

`POST /api/properties/{id}/add`: Adds the specified properties to a BLOB item. Returns 201, or 404 if the item does not exist.

`POST /api/properties/{id}/set`: Sets the specified properties for a BLOB item, replacing all the existing ones. Returns 201, or 404 if the item does not exist.

### User

`GET /api/users`: Gets the specified page from the list of registered users. Use page size=0 to get all the users at once.

`PUT /api/users`: Updates the specified user data.

`GET /api/users/{name}`: Gets the details about the user with the specified ID.

`GET /api/user-info`: Gets the details about the current user.

`GET /api/users-from-names`: Gets information about all the users whose names are specified.

`POST /api/users/{name}/roles`: Adds the user to the specified roles.

`DELETE /api/users/{name}/roles`: Removes the user from the specified roles.

## CLI Tool

The CLI tool provides a rich console UI with progress bars, tables and colors. Use `./blob --help` for the list of commands, and `./blob <command> --help` for each command's options. Press Ctrl+C to cancel a running command.

Note: when using reserved characters like `*` or `|` in UNIX-based OS (Linux, MacOS) remember to escape it with a backslash (e.g. `\*.xml`) or include the value in quotes.

>💡 In bash, enclosing characters in double quotes preserves the literal value of all characters within double quotes (`"..."`), with the exception of dollar, backtick, and backslash. The backslash retains its special meaning only when followed by one of the following characters: dollar, backtick, double quote, backslash, or newline.

The CLI settings are read from `appsettings.json` beside the executable, and from environment variables:

- `ApiRootUri`: the root URI of the BLOB API (e.g. `http://localhost:2418/api/`).
- `HttpTimeout`: the HTTP timeout (default `00:10:00`), to be increased if you transfer very large files on slow connections.
- `LogDirectory`: the directory of the CLI log file `blob-log.txt` (default: the executable's directory).

### Credentials

Commands requiring authentication accept options `-u <USER>` and `-p <PASSWORD>`. When not specified, you are prompted for them (the password is not echoed).

The commands accessing the BLOB store (`list`, `get-info`, `delete`, `upload`, `download`, `add-props`) can also read credentials from the environment variables `SIMPLEBLOB_USER` and `SIMPLEBLOB_PASSWORD`, used when the corresponding option is not specified. Using environment variables or the prompt avoids leaving passwords in your shell history. These commands also accept `--verbose` to show full error details.

### Exit Codes

- `0`: success.
- `1`: the requested item was not found.
- `2`: error (including invalid options, login failure or API errors).
- `130`: cancelled by the user (Ctrl+C).

### List Command

- 🔒 roles: `admin`, `browser`

🎯 Show a paged list of BLOB items.

>Note that for added security a user with `reader`/`writer` role but without the `browser` (or `admin`) role cannot get the list of items. This way, they can just retrieve a file if they have its name, but they are not able to find out which files are present.

```bash
./blob list [-n <NUMBER>] [-z <SIZE>] [-i <ITEM_ID>] [-t <MIME_TYPE>] [--datemin <DATE>] [--datemax <DATE>] [--szmin <SIZE>] [--szmax <SIZE>] [-l <USER_NAME>] [--props <PROPERTIES>] [-f <FILE_PATH>] [-r] [-u <USER>] [-p <PASSWORD>]
```

- `-n <NUMBER>` the page number (1-N). Default=1.
- `-z <SIZE>` the page size (1-100). Default=20.
- `-i <ITEM_ID>` the BLOB ID filter. You can use wildcards `*` and `?`.
- `-t <MIME_TYPE>` (or `-m`) the MIME type filter.
- `--datemin <DATE>` the minimum last-modified date filter (UTC): each date has format `YYYY-MM-DD`, optionally followed by a time.
- `--datemax <DATE>` the maximum last-modified date filter (UTC).
- `--szmin <SIZE>` the minimum size filter (in bytes).
- `--szmax <SIZE>` the maximum size filter (in bytes).
- `-l <USER_NAME>` the user filter. This is the user who last modified the item or its content.
- `--props <PROPERTIES>` the property filter. This is a comma-delimited string, where each property is expressed as name`=`value. Any of these properties must match for the item to match. Values can include the wildcards `*` and `?`; a name without value (or with value `*`) matches any value of that property.
- `-f <FILE_PATH>` the output file path. If not specified, the output will be displayed, rather than saved into a file.
- `-r`: raw list, i.e. list all the item IDs only (one per line, without any decoration), from all the matching pages. This can be used to get a list of item IDs for some further processing, like when you want to delete all the items or all the items matching some criteria (such commands are not available for security reasons).

Examples:

```bash
./blob list -n 1 -z 10
./blob list --props "author=Verg*,lang"
./blob list -i "texts|*" -r -f ids.txt
```

### GetInfo Command

- 🔒 roles: all

🎯 Get information about an item: the item itself, its properties, and its content metadata.

```bash
./blob get-info <ITEM_ID> [-f <FILE_PATH>] [-u <USER>] [-p <PASSWORD>]
```

- `<ITEM_ID>` the ID of the item to get info for.
- `-f <FILE_PATH>` the output file path. If not specified, the output will be displayed.

Example:

```bash
./blob get-info "samples|fam-ge-tro-ric711-000000_01"
```

### Delete Command

- 🔒 roles: `admin`, `browser`, `writer`

🎯 Delete the specified BLOB item, with its content and properties.

```bash
./blob delete <ITEM_ID> [-y] [-u <USER>] [-p <PASSWORD>]
```

- `<ITEM_ID>` is the ID of the item to delete.
- `-y` (or `-c`, `--yes`) skips the confirmation prompt.

Example:

```bash
./blob delete "samples|fam-ge-tro-ric711-000000_01" -y
```

### Upload Command

- 🔒 roles: `admin`, `browser`, `writer`

🎯 Upload a set of files, as defined from an input folder and a files mask. The mask can be a regular file system mask, or a regular expression. Also, files can be recursively searched starting from the input folder.

You might also want to specify the MIME type for the files to upload. If you don't specify any, the type will be automatically derived from the file extension, when possible. This follows the mapping of MIME types defined in `blob/Assets/MimeTypes.csv` (as derived from this [list of common MIME types](https://gist.github.com/jimschubert/94894c938d8f9f64c6863b28c70a22cc)). You can direct the tool to use another file, as far as it has the same structure: a CSV file with a header row and at least 2 columns with name `extension` and `type`.

Each file can have a companion metadata file, i.e. a delimited text file without header, where each row has a property name and its value, e.g.:

```txt
author,Vergilius
title,"Aeneis, liber I"
```

When a metadata file is found, its properties replace all the existing properties of the uploaded item. If it includes a property named `id`, its value is used as the item ID; otherwise, the ID is the file path relative to the input directory, with directory separators replaced by the ID separator (`--idsep`).

Before uploading, the command checks all the files (preflight): it reads their metadata, builds their IDs and determines their MIME types. If any error is found (e.g. an unknown MIME type, an invalid metadata file or an invalid ID), nothing is uploaded and all the errors are listed. Upload stops at the first error.

```bash
./blob upload <INPUT_DIR> <FILE_MASK> [-x] [-r] [-t <MIME_TYPE>] [-e <TYPES_FILE_PATH>] [-m <EXTENSION>] [--metapfx <PREFIX>] [--metasfx <SUFFIX>] [--metasep <SEPARATOR>] [--idsep <SEPARATOR>] [--noext <EXTENSION>] [-c] [-d] [-u <USER>] [-p <PASSWORD>]
```

- `INPUT_DIR` is the input directory.
- `FILE_MASK` is the file mask. It can be a regular expression (matched against file names, case insensitive) if `-x` is specified.
- `-x` specifies that `FILE_MASK` is a regular expression pattern.
- `-r` recurses subdirectories.
- `-t <MIME_TYPE>` specifies the MIME type for _all_ the files matched. Do not specify this option if you want the type to be derived (when possible) from the file's extension.
- `-e <TYPES_FILE_PATH>` the optional CSV MIME types file path, when you want to override the default list of MIME types.
- `-m <EXTENSION>` or `--meta`: the extension replacing that of the content filename to build the correspondent metadata filename (e.g. `-m .meta`: `doc.txt` → `doc.meta`). Default is empty (no metadata).
- `--metapfx <PREFIX>`: the prefix inserted before the content filename's extension to build the correspondent metadata filename (e.g. `--metapfx _meta`: `doc.txt` → `doc_meta.txt`). This overrides `-m`.
- `--metasfx <SUFFIX>`: the suffix appended to the filename built according to the other `meta` options, or to the content filename when they are not set (e.g. `--metasfx .meta`: `doc.txt` → `doc.txt.meta`).
- `--metasep <SEPARATOR>` the separator used for the metadata file: a single character, or `\t` (or `tab`) for tab. The default is comma (`,`).
- `--idsep <SEPARATOR>` the separator used in BLOB IDs in a file-system like convention. The default is pipe (`|`). Slashes (`/` or `\`) automatically get converted into this separator when using file paths as IDs.
- `--noext <EXTENSION>` (repeatable): the extension(s) to exclude from upload (e.g. `.ini`).
- `-c` to check the file before uploading it. If the file size and CRC-32 are the same of the stored content, its metadata and properties are uploaded, but its content is not. This speeds up the process when some of the files have not changed.
- `-d` dry (preflight) run: show the files which would be uploaded, with their IDs, MIME types and properties count, without writing data.

Metadata files matching the `meta` options are never uploaded as content.

Example:

```bash
./blob upload ./docs/ "*.xml" -r --metasfx .meta -c
```

### Download Command

- 🔒 roles: all

🎯 Download all the files matching the specified filters into a root directory, together with their metadata companion file. If the file IDs include a path separator character (which by default is `|`), the same directory structure gets created under the output root folder. Characters not valid in file names are replaced with `_`, and IDs can never write outside of the output directory. Items without content are skipped.

Each file is first downloaded into a temporary `.part` file, which is renamed only when the download completes.

```bash
./blob download <OUTPUT_DIR> [-n <NUMBER>] [-z <SIZE] [-i <ITEM_ID] [-t <MIME_TYPE>] [--datemin <DATE>] [--datemax <DATE>] [--szmin <SIZE>] [--szmax <SIZE>] [-l <USER_NAME>] [--props <PROPERTIES>] [--pages <LIMIT>] [-e <EXTENSION>] [--metasep <SEPARATOR>] [--idsep <SEPARATOR>] [-u <USER>] [-p <PASSWORD>]
```

- `<OUTPUT_DIR>` the output directory.
- the filtering options are the same of the [list command](#list-command).
- `--pages` the maximum count of pages to retrieve. Default=0, i.e. get all the pages.
- `-e` the metadata file extension, appended to the content file name (e.g. `doc.txt` → `doc.txt.meta`). Default is `.meta`. The metadata file includes all the item's properties, plus its `id` (unless already present). You can thus upload the downloaded files again with `--metasfx .meta`.
- `--metasep` the separator used for the metadata file. The default is comma (`,`).
- `--idsep` the virtual path separator used in item IDs. The default is pipe (`|`).

Example:

```bash
./blob download ./down/ -i "texts|*"
```

### Add Properties Command

- 🔒 roles: `admin`, `browser`, `writer`

🎯 Add the specified properties to a BLOB item. The properties can be just added, or can replace all the existing properties of the item, according to the option chosen. Thus, you can also use this command to remove all the properties from an item.

```bash
./blob add-props <ITEM_ID> [PROPERTY]* [-f <METADATA_PATH>] [--metasep <SEPARATOR>] [-r] [-u <USER>] [-p <PASSWORD>]
```

- `<ITEM_ID>` the item ID to add properties to.
- `[PROPERTY]` the property to set, expressed as name`=`value (a name without `=` gets an empty value). You can repeat this argument for each property you want to set.
- `-f <METADATA_PATH>` the optional metadata file path. If specified, properties will be loaded from that file. This is a delimited file without header.
- `--metasep <SEPARATOR>` the separator used for the metadata file. The default is comma (`,`).
- `-r` remove all the existing properties before adding the new ones (if any). Using `-r` without properties removes all the properties of the item.

>If both the metadata file and arguments are used to specify properties, these will be combined together.

Example:

```bash
./blob add-props aeneis.txt author=Vergilius
```

### List Users Command

- 🔒 roles: all

🎯 List the registered users.

```bash
./blob list-users [-n <NUMBER>] [-z <SIZE>] [-m <NAME>] [-f <FILE_PATH>] [-u <USER>] [-p <PASSWORD>]
```

- `-n <NUMBER>` the page number (1-N). Default=1.
- `-z <SIZE>` the page size. Default=20.
- `-m <NAME>` the user name or ID filter. Any portion of the name/ID must match the filter.
- `-f <FILE_PATH>` the output file path. If not specified, the output will be displayed.

Example:

```bash
./blob list-users
```

### Add User Command

- 🔒 roles: `admin`

🎯 Add a new user account to the BLOB service.

```bash
./blob add-user <USER_NAME> <USER_PWD> <USER_EMAIL> <FIRST_NAME> <LAST_NAME> [-u <USER>] [-p <PASSWORD>]
```

where:

- `<USER_NAME>` the name of the user to add. This is the username and must be unique in the service.
- `<USER_PWD>` the password for the user being added.
- `<USER_EMAIL>` the email address of the user being added.
- `<FIRST_NAME>` the first name of the user being added.
- `<LAST_NAME>` the last name of the user being added.

Example:

```bash
./blob add-user tester "P4ss-W0rd!" tester@somewhere.org Mario Rossi
```

### Delete User Command

- 🔒 roles: `admin`

🎯 Delete a user account from the BLOB service.

```bash
./blob delete-user <USER_NAME> [-c] [-u <USER>] [-p <PASSWORD>]
```

- `<USER_NAME>` the name of the user to delete.
- `-c` skips the confirmation prompt.

Example:

```bash
./blob delete-user tester -c
```

### Add User Roles Command

- 🔒 roles: `admin`

🎯 Add the specified roles to a user.  Available roles are:

- `admin`: administrator: can do everything and manage accounts.
- `browser`: is a `writer` and a `reader`, with the added ability of _browsing_ the BLOB store.
- `writer`: is a `reader`, with the added ability of _writing_ (upload/delete files) to the BLOB store.
- `reader`: can only read a known file from the BLOB store.

```bash
./blob add-user-roles <USER_NAME> <USER_ROLE>+ [-u <USER>] [-p <PASSWORD>]
```

- `<USER_NAME>` the name of the user to add roles to.
- `<USER_ROLE>` the name of the role to add. Repeat this option for all the roles you want to add.

Example:

```bash
./blob add-user-roles tester admin browser
```

### Delete User Roles Command

- 🔒 roles: `admin`

Delete the specified role(s) of a user.

```bash
./blob delete-user-roles <USER_NAME> <USER_ROLE>+ [-u <USER>] [-p <PASSWORD>]
```

- `<USER_NAME>` the name of the user to remove roles from.
- `<USER_ROLE>` the name of the role to remove. Repeat this option for all the roles you want to delete.

Example:

```bash
./blob delete-user-roles tester admin
```

### Update User Command

- 🔒 roles: `admin`

🎯 Update the editable properties of a user. Only the properties explicitly specified by options will be updated.

```bash
./blob update-user <USER_NAME> [-e <EMAIL>] [-c <VALUE>] [-f <NAME>] [-l <NAME>] [-k <STATE>] [-u <USER>] [-p <PASSWORD>]
```

- `USER_NAME` the name of the user to update.
- `-e` the user's email address.
- `-c <VALUE>` set (1) or revoke (0) the user's email address confirmation.
- `-f <NAME>` set first name.
- `-l <NAME>` set last name.
- `-k <STATE>` set lockout enabled on (`1`) / off (`0`).

Example:

```bash
./blob update-user tester -c 1
```

### Show Settings Command

- 🔒 roles: any

🎯 Show relevant tool's settings, like the root URI of the BLOB API service used by this client tool.

```bash
./blob settings
```

## Testing

Run all the tests with:

```bash
dotnet test --solution SimpleBlob.sln
```

The tests use xUnit v3 on the Microsoft Testing Platform. The PostgreSQL tests (`SimpleBlob.PgSql.Test`) need a PostgreSQL server: by default they connect to `localhost:5432` with user and password `postgres`, creating a `blob-test` database. You can change the connection string template (with `{0}` as the database name placeholder) via the `SIMPLEBLOB_TEST_CS` environment variable. When the server is not reachable, these tests are skipped. For instance, to start a disposable server:

```bash
docker run --name blob-test-pg -e POSTGRES_PASSWORD=postgres -p 5432:5432 -d postgres:18
```

## History

See [CHANGELOG](CHANGELOG.md).
