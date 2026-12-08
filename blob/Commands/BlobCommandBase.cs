using Fusi.Cli.Auth.Commands;
using Fusi.Cli.Auth.Services;
using Serilog;
using SimpleBlob.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.ComponentModel;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Base class for commands calling the BLOB API: it handles credentials,
/// login, the API client, cancellation (Ctrl+C) and errors.
/// </summary>
/// <typeparam name="TSettings">The settings type.</typeparam>
/// <param name="settings">The CLI settings.</param>
internal abstract class BlobCommandBase<TSettings>(ICliAuthSettings settings)
    : AsyncCommand<TSettings> where TSettings : BlobCommandSettings
{
    /// <summary>The exit code for success.</summary>
    public const int EXIT_OK = 0;
    /// <summary>The exit code when the requested resource was not found.</summary>
    public const int EXIT_NOT_FOUND = 1;
    /// <summary>The exit code for errors.</summary>
    public const int EXIT_ERROR = 2;
    /// <summary>The exit code when cancelled by the user (Ctrl+C).</summary>
    public const int EXIT_CANCELLED = 130;

    /// <summary>
    /// The environment variable used for the user name when not specified.
    /// </summary>
    public const string ENV_USER = "SIMPLEBLOB_USER";

    /// <summary>
    /// The environment variable used for the password when not specified.
    /// </summary>
    public const string ENV_PASSWORD = "SIMPLEBLOB_PASSWORD";

    /// <summary>
    /// Gets the CLI settings.
    /// </summary>
    protected ICliAuthSettings CliSettings { get; } = settings
        ?? throw new ArgumentNullException(nameof(settings));

    /// <summary>
    /// Gets the command title, displayed in a rule at the start.
    /// </summary>
    protected abstract string Title { get; }

    /// <summary>
    /// Gets the color of the title rule.
    /// </summary>
    protected virtual Color TitleColor => Color.Green;

    /// <summary>
    /// Runs the command once logged in.
    /// </summary>
    /// <param name="client">The API client.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Exit code.</returns>
    protected abstract Task<int> RunAsync(BlobApiClient client,
        TSettings settings, CancellationToken cancel);

    /// <summary>
    /// Validates the settings before logging in. Override to add checks.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <returns>Error message or null if valid.</returns>
    protected virtual string? ValidateSettings(TSettings settings) => null;

    /// <summary>
    /// Determines whether the command output must be plain data, e.g.
    /// for piping it to other programs: in this case, no title is shown.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <returns>True if plain.</returns>
    protected virtual bool IsPlainOutput(TSettings settings) => false;

    public sealed override async Task<int> ExecuteAsync(CommandContext context,
        TSettings settings, CancellationToken cancellationToken)
    {
        if (!IsPlainOutput(settings))
        {
            AnsiConsole.Write(new Rule($"[bold]{Markup.Escape(Title)}[/]")
                .LeftJustified()
                .RuleStyle(new Style(TitleColor)));
        }
        Log.Information("--- {Command} ---", context.Name);

        string? error = ValidateSettings(settings);
        if (error != null)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]{error}[/]");
            return EXIT_ERROR;
        }

        try
        {
            // credentials from options, environment, or prompt
            LoginCredentials credentials = new(
                settings.User ?? Environment.GetEnvironmentVariable(ENV_USER),
                settings.Password ??
                    Environment.GetEnvironmentVariable(ENV_PASSWORD));
            credentials.PromptIfRequired();

            ApiLogin? login;
            try
            {
                login = await CommandHelper.LoginAndNotify(
                    CliSettings.ApiRootUri, credentials);
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized
                or HttpStatusCode.Forbidden)
            {
                Log.Warning("Login failed for {UserName}", credentials.UserName);
                AnsiConsole.MarkupLine("[red]Login failed: invalid " +
                    "credentials, or account locked out[/]");
                return EXIT_ERROR;
            }
            if (login == null) return EXIT_ERROR;
            Log.Information("Logged in as {UserName}", credentials.UserName);

            using BlobApiClient client = new(CliSettings.ApiRootUri,
                login.Token, CliAppContext.HttpTimeout);
            int result = await RunAsync(client, settings, cancellationToken);
            Log.Information("{Command} completed with exit code {ExitCode}",
                context.Name, result);
            return result;
        }
        catch (OperationCanceledException) when
            (cancellationToken.IsCancellationRequested)
        {
            Log.Warning("{Command} cancelled", context.Name);
            AnsiConsole.MarkupLine("[yellow]Cancelled.[/]");
            return EXIT_CANCELLED;
        }
        catch (Exception ex)
        {
            CliHelper.ShowError(ex, settings.Verbose);
            return EXIT_ERROR;
        }
    }
}

/// <summary>
/// Base settings for BLOB commands.
/// </summary>
internal class BlobCommandSettings : AuthCommandSettings
{
    [CommandOption("--verbose")]
    [Description("Show error details")]
    public bool Verbose { get; set; }
}
