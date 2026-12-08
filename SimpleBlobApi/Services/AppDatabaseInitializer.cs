using Fusi.Api.Auth.Models;
using Fusi.Api.Auth.Services;
using Fusi.DbManager.PgSql;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SimpleBlob.PgSql;
using System;
using System.IO;
using System.Reflection;

namespace SimpleBlobApi.Services;

/// <summary>
/// Application's databases initializer. This creates the accounts database
/// and the BLOB store database when they do not exist (they can also be
/// the same database), and seeds the stock user accounts.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
public sealed class AppDatabaseInitializer(IServiceProvider serviceProvider) :
    AuthDatabaseInitializer<NamedUser, IdentityRole, NamedSeededUserOptions>(
        serviceProvider)
{
    private const string AUTH_SQL_RESOURCE = "SimpleBlobApi.Assets.Auth.pgsql";

    /// <summary>
    /// Initializes the user.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="options">The options.</param>
    protected override void InitUser(NamedUser user,
        NamedSeededUserOptions options)
    {
        base.InitUser(user, options);

        user.FirstName = options.FirstName;
        user.LastName = options.LastName;
    }

    private static string LoadAuthSql()
    {
        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(AUTH_SQL_RESOURCE)
            ?? throw new InvalidOperationException(
                "Embedded resource not found: " + AUTH_SQL_RESOURCE);
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Initializes the databases.
    /// </summary>
    protected override void InitDatabase()
    {
        string authName = Configuration.GetValue<string>("DatabaseNames:Auth")
            ?? throw new InvalidOperationException(
                "Missing configuration: DatabaseNames:Auth");
        string dataName = Configuration.GetValue<string>("DatabaseNames:Data")
            ?? authName;
        bool shared = string.Equals(authName, dataName,
            StringComparison.Ordinal);

        // auth database (including the BLOB schema when shared)
        Logger.LogInformation("Checking for auth database {DatabaseName}",
            authName);
        PgSqlDbManager authManager = new(
            Configuration.GetConnectionString("Auth")
            ?? throw new InvalidOperationException(
                "Missing connection string: Auth"));
        if (!authManager.Exists(authName))
        {
            Logger.LogInformation("Creating auth database {DatabaseName}",
                authName);
            authManager.CreateDatabase(authName, LoadAuthSql(),
                shared ? PgSqlSimpleBlobStore.GetDDL() : null);
            Logger.LogInformation("Auth database {DatabaseName} created",
                authName);
        }
        if (shared) return;

        // BLOB database when distinct from auth
        Logger.LogInformation("Checking for BLOB database {DatabaseName}",
            dataName);
        PgSqlDbManager dataManager = new(
            Configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Missing connection string: Default"));
        if (!dataManager.Exists(dataName))
        {
            Logger.LogInformation("Creating BLOB database {DatabaseName}",
                dataName);
            dataManager.CreateDatabase(dataName,
                PgSqlSimpleBlobStore.GetDDL(), null);
            Logger.LogInformation("BLOB database {DatabaseName} created",
                dataName);
        }
    }
}
