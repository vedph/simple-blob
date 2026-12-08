using Fusi.Cli.Auth.Services;
using Fusi.Tools.Data;
using SimpleBlob.Cli.Services;
using SimpleBlob.Core;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// List items command.
/// </summary>
/// <param name="settings">The CLI settings.</param>
internal sealed class ListCommand(ICliAuthSettings settings)
    : BlobCommandBase<ListCommandSettings>(settings)
{
    protected override string Title => "List items";

    protected override bool IsPlainOutput(ListCommandSettings settings) =>
        settings.IdOnly && string.IsNullOrEmpty(settings.OutputPath);

    private static void WriteRichPage(DataPage<BlobItem> page)
    {
        Table table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn(new TableColumn("[bold]#[/]").RightAligned())
            .AddColumn("[bold]ID[/]")
            .AddColumn("[bold]user[/]")
            .AddColumn("[bold]modified (UTC)[/]");

        int n = (page.PageNumber - 1) * page.PageSize;
        foreach (BlobItem item in page.Items)
        {
            table.AddRow(
                new Text((++n).ToString(CultureInfo.InvariantCulture),
                    new Style(Color.Grey)),
                new Text(item.Id, new Style(Color.Cyan1)),
                new Text(item.UserId),
                new Text(item.DateModified.ToString("yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture)));
        }
        table.Caption($"page {page.PageNumber}/{page.PageCount} " +
            $"— {page.Total} item(s)");

        AnsiConsole.Write(table);
    }

    private static void WritePlainPage(DataPage<BlobItem> page,
        TextWriter writer)
    {
        writer.WriteLine($"--- {page.PageNumber}/{page.PageCount}");

        int n = (page.PageNumber - 1) * page.PageSize;
        foreach (BlobItem item in page.Items)
        {
            writer.WriteLine($"[{++n}]");
            writer.WriteLine($"  - ID: {item.Id}");
            writer.WriteLine($"  - User ID: {item.UserId}");
            writer.WriteLine("  - Modified: " + item.DateModified.ToString(
                "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            writer.WriteLine();
        }
    }

    private static async Task<int> ListPageAsync(BlobApiClient client,
        ListCommandSettings settings, CancellationToken cancel)
    {
        DataPage<BlobItem> page = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Fetching items...", _ => client.GetItemsAsync(
                ItemListQuery.Build(settings), cancel));

        if (string.IsNullOrEmpty(settings.OutputPath))
        {
            if (page.Total == 0)
                AnsiConsole.MarkupLine("[yellow]No matching items.[/]");
            else
                WriteRichPage(page);
        }
        else
        {
            await using StreamWriter writer = new(settings.OutputPath, false,
                new UTF8Encoding(false));
            WritePlainPage(page, writer);
            AnsiConsole.MarkupLineInterpolated(
                $"[green]{page.Items.Count}[/] item(s) of {page.Total} saved to [cyan]{settings.OutputPath}[/]");
        }
        return page.Total;
    }

    private static async Task<int> ListIdsAsync(BlobApiClient client,
        ListCommandSettings settings, CancellationToken cancel)
    {
        await using StreamWriter? writer = string.IsNullOrEmpty(
            settings.OutputPath)
            ? null
            : new StreamWriter(settings.OutputPath, false,
                new UTF8Encoding(false));

        int count = 0;
        for (int pageNr = settings.PageNumber; ; pageNr++)
        {
            DataPage<BlobItem> page = await client.GetItemsAsync(
                ItemListQuery.Build(settings, pageNr), cancel);
            foreach (BlobItem item in page.Items)
            {
                // plain output, suitable for piping
                if (writer == null) Console.WriteLine(item.Id);
                else await writer.WriteLineAsync(item.Id);
                count++;
            }
            if (pageNr >= page.PageCount) break;
        }

        if (writer != null)
        {
            AnsiConsole.MarkupLineInterpolated(
                $"[green]{count}[/] ID(s) saved to [cyan]{settings.OutputPath}[/]");
        }
        return count;
    }

    protected override async Task<int> RunAsync(BlobApiClient client,
        ListCommandSettings settings, CancellationToken cancel)
    {
        if (settings.IdOnly) await ListIdsAsync(client, settings, cancel);
        else await ListPageAsync(client, settings, cancel);
        return EXIT_OK;
    }
}

internal sealed class ListCommandSettings : ItemListSettings
{
    [CommandOption("-f|--file <FILE_PATH>")]
    [Description("The path to the output file (if not set, the output will " +
        "be displayed)")]
    public string? OutputPath { get; set; }

    [CommandOption("-r|--raw")]
    [Description("List item IDs only from all the pages, starting from the " +
        "specified one")]
    public bool IdOnly { get; set; }
}
