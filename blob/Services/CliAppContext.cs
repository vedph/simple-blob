using Microsoft.Extensions.Configuration;
using Serilog;
using System;
using System.IO;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// CLI application context: configuration and logging.
/// </summary>
internal static class CliAppContext
{
    /// <summary>
    /// The name of the settings file, located next to the executable.
    /// </summary>
    public const string SETTINGS_FILE = "appsettings.json";

    private static IConfiguration? _configuration;

    /// <summary>
    /// Gets the configuration, loaded from <see cref="SETTINGS_FILE"/> in the
    /// executable's directory, and from environment variables (which
    /// override it).
    /// </summary>
    public static IConfiguration Configuration => _configuration ??=
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile(SETTINGS_FILE, optional: true)
            .AddEnvironmentVariables()
            .Build();

    /// <summary>
    /// Gets the API root URI, always ending with a slash.
    /// </summary>
    public static string ApiRootUri
    {
        get
        {
            string uri = Configuration["ApiRootUri"]
                ?? "http://localhost:2418/api/";
            return uri.EndsWith('/') ? uri : uri + "/";
        }
    }

    /// <summary>
    /// Gets the timeout of HTTP requests. This must be long enough to
    /// upload or download the largest files.
    /// </summary>
    public static TimeSpan HttpTimeout =>
        Configuration.GetValue("HttpTimeout", TimeSpan.FromMinutes(10));

    /// <summary>
    /// Gets the path to the log file.
    /// </summary>
    public static string LogFilePath => Path.Combine(
        Configuration["LogDirectory"] is string dir && dir.Length > 0
            ? dir : AppContext.BaseDirectory,
        "blob-log.txt");

    /// <summary>
    /// Configures the global Serilog logger to write to a daily rolling
    /// file.
    /// </summary>
    public static void ConfigureLogging()
    {
        Log.Logger = new LoggerConfiguration()
#if DEBUG
            .MinimumLevel.Debug()
#else
            .MinimumLevel.Information()
#endif
            .Enrich.FromLogContext()
            .WriteTo.File(LogFilePath, rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 31,
                formatProvider: System.Globalization.CultureInfo.InvariantCulture)
            .CreateLogger();
    }
}
