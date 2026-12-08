using Fusi.DbManager.PgSql;
using Npgsql;
using System;
using System.Threading.Tasks;
using Xunit;

namespace SimpleBlob.PgSql.Test;

/// <summary>
/// Test database fixture. The connection string template (with <c>{0}</c>
/// as the database name placeholder) can be set in the
/// <c>SIMPLEBLOB_TEST_CS</c> environment variable; default is a local
/// PostgreSQL with user and password <c>postgres</c>. When the server
/// is not reachable, the database tests are skipped.
/// </summary>
public sealed class PgSqlTestDatabase : IAsyncLifetime
{
    public const string DB = "blob-test";
    private const string DEFAULT_CS =
        "User ID=postgres;Password=postgres;Host=localhost;Port=5432;" +
        "Database={0};Timeout=3";

    private readonly string _csTemplate =
        Environment.GetEnvironmentVariable("SIMPLEBLOB_TEST_CS") ?? DEFAULT_CS;
    private PgSqlDbManager? _manager;

    /// <summary>
    /// True if the database is available.
    /// </summary>
    public bool IsAvailable { get; private set; }

    /// <summary>
    /// Gets the connection string to the test database.
    /// </summary>
    public string ConnectionString => string.Format(_csTemplate, DB);

    public async ValueTask InitializeAsync()
    {
        try
        {
            await using NpgsqlConnection connection =
                new(string.Format(_csTemplate, "postgres"));
            await connection.OpenAsync();
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            IsAvailable = false;
            return;
        }

        _manager = new PgSqlDbManager(_csTemplate);
        if (!_manager.Exists(DB))
            _manager.CreateDatabase(DB, PgSqlSimpleBlobStore.GetDDL(), null);
        IsAvailable = true;
    }

    /// <summary>
    /// Ensures that the database is available (else skips the test) and
    /// clears it.
    /// </summary>
    public void Reset()
    {
        Assert.SkipUnless(IsAvailable,
            "PostgreSQL test server not available");
        _manager!.ClearDatabase(DB);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

[CollectionDefinition(nameof(PgSqlCollection), DisableParallelization = true)]
public sealed class PgSqlCollection : ICollectionFixture<PgSqlTestDatabase>
{
}
