using Fusi.Cli.Auth.Services;
using SimpleBlob.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Show settings command.
/// </summary>
/// <param name="settings">The CLI settings.</param>
internal sealed class ShowSettingsCommand(ICliAuthSettings settings)
    : AsyncCommand
{
    private readonly ICliAuthSettings _settings = settings
        ?? throw new ArgumentNullException(nameof(settings));

    public override Task<int> ExecuteAsync(CommandContext context,
        CancellationToken cancellationToken)
    {
        string settingsPath = Path.Combine(AppContext.BaseDirectory,
            CliAppContext.SETTINGS_FILE);

        Table table = new Table()
            .Border(TableBorder.Rounded)
            .Title("blob settings")
            .AddColumn("[bold]setting[/]")
            .AddColumn("[bold]value[/]");
        table.AddRow(new Text("API root URI"),
            new Text(_settings.ApiRootUri, new Style(Color.Cyan1)));
        table.AddRow(new Text("HTTP timeout"),
            new Text(CliAppContext.HttpTimeout.ToString()));
        table.AddRow(new Text("settings file"), new Text(settingsPath +
            (File.Exists(settingsPath) ? "" : " (not found)")));
        table.AddRow(new Text("log file"), new Text(CliAppContext.LogFilePath));
        table.AddRow(new Text("user from env"), new Text(
            Environment.GetEnvironmentVariable(
                BlobCommandBase<BlobCommandSettings>.ENV_USER) ?? "-"));
        table.AddRow(new Text("password from env"), new Text(
            Environment.GetEnvironmentVariable(
                BlobCommandBase<BlobCommandSettings>.ENV_PASSWORD) != null
                ? "set" : "-"));
        AnsiConsole.Write(table);

        return Task.FromResult(0);
    }
}
