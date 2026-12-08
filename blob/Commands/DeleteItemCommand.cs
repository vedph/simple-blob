using Fusi.Cli.Auth.Services;
using Serilog;
using SimpleBlob.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Delete item command.
/// </summary>
/// <param name="settings">The CLI settings.</param>
internal sealed class DeleteItemCommand(ICliAuthSettings settings)
    : BlobCommandBase<DeleteItemCommandSettings>(settings)
{
    protected override string Title => "Delete item";
    protected override Color TitleColor => Color.Red;

    protected override async Task<int> RunAsync(BlobApiClient client,
        DeleteItemCommandSettings settings, CancellationToken cancel)
    {
        string id = settings.Id!;

        if (!settings.IsConfirmed &&
            !await AnsiConsole.PromptAsync(new ConfirmationPrompt(
                $"Delete item [cyan]{Markup.Escape(id)}[/] with its content " +
                "and properties?") { DefaultValue = false }, cancel))
        {
            AnsiConsole.MarkupLine("[grey]Nothing deleted.[/]");
            return EXIT_OK;
        }

        bool deleted = await AnsiConsole.Status().Spinner(Spinner.Known.Dots)
            .StartAsync("Deleting item...",
                _ => client.DeleteItemAsync(id, cancel));

        if (!deleted)
        {
            AnsiConsole.MarkupLineInterpolated($"[yellow]Item not found: {id}[/]");
            return EXIT_NOT_FOUND;
        }

        Log.Information("Deleted item {ItemId}", id);
        AnsiConsole.MarkupLineInterpolated($"[green]Deleted item[/] [cyan]{id}[/]");
        return EXIT_OK;
    }
}

internal sealed class DeleteItemCommandSettings : BlobCommandSettings
{
    [CommandArgument(0, "<ITEM_ID>")]
    [Description("The ID of the item to delete")]
    public string? Id { get; set; }

    [CommandOption("-c|-y|--yes")]
    [Description("Automatically confirm operation (no prompt)")]
    public bool IsConfirmed { get; set; }
}
