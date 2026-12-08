using Fusi.Cli.Auth.Services;
using SimpleBlob.Api.Models;
using SimpleBlob.Cli.Services;
using SimpleBlob.Core;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Get item information command.
/// </summary>
/// <param name="settings">The CLI settings.</param>
internal sealed class GetInfoCommand(ICliAuthSettings settings)
    : BlobCommandBase<GetInfoCommandSettings>(settings)
{
    protected override string Title => "Item info";

    private static string FormatDate(System.DateTime dt) =>
        dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static void WriteRichItemInfo(BlobItem item,
        BlobItemProperty[] properties, BlobItemContentMetaModel? contentMeta)
    {
        Grid itemGrid = new Grid().AddColumn().AddColumn();
        itemGrid.AddRow(new Markup("[grey]ID[/]"),
            new Text(item.Id, new Style(Color.Cyan1)));
        itemGrid.AddRow(new Markup("[grey]user[/]"), new Text(item.UserId));
        itemGrid.AddRow(new Markup("[grey]modified (UTC)[/]"),
            new Text(FormatDate(item.DateModified)));
        AnsiConsole.Write(new Panel(itemGrid)
            .Header("item").Border(BoxBorder.Rounded).Expand());

        if (properties.Length > 0)
        {
            Table table = new Table()
                .Border(TableBorder.Rounded)
                .Title("properties")
                .AddColumn(new TableColumn("[bold]#[/]").RightAligned())
                .AddColumn("[bold]name[/]")
                .AddColumn("[bold]value[/]")
                .Expand();
            int n = 0;
            foreach (BlobItemProperty p in properties)
            {
                table.AddRow(
                    new Text((++n).ToString(CultureInfo.InvariantCulture),
                        new Style(Color.Grey)),
                    new Text(p.Name, new Style(Color.Cyan1)),
                    new Text(p.Value, new Style(Color.Yellow)));
            }
            AnsiConsole.Write(table);
        }
        else
        {
            AnsiConsole.MarkupLine("[grey]No properties.[/]");
        }

        if (contentMeta != null)
        {
            Grid grid = new Grid().AddColumn().AddColumn();
            grid.AddRow(new Markup("[grey]MIME type[/]"),
                new Text(contentMeta.MimeType, new Style(Color.Yellow)));
            grid.AddRow(new Markup("[grey]size[/]"), new Text(
                contentMeta.Size < 1024
                    ? CliHelper.FormatSize(contentMeta.Size)
                    : $"{CliHelper.FormatSize(contentMeta.Size)} " +
                      $"({contentMeta.Size:N0} B)"));
            grid.AddRow(new Markup("[grey]hash (CRC-32)[/]"),
                new Text(contentMeta.Hash.ToString("x8",
                    CultureInfo.InvariantCulture)));
            grid.AddRow(new Markup("[grey]user[/]"),
                new Text(contentMeta.UserId));
            grid.AddRow(new Markup("[grey]modified (UTC)[/]"),
                new Text(FormatDate(contentMeta.DateModified)));
            AnsiConsole.Write(new Panel(grid)
                .Header("content").Border(BoxBorder.Rounded).Expand());
        }
        else
        {
            AnsiConsole.MarkupLine("[yellow]No content.[/]");
        }
    }

    private static void WritePlainItemInfo(BlobItem item,
        BlobItemProperty[] properties, BlobItemContentMetaModel? contentMeta,
        TextWriter writer)
    {
        writer.WriteLine(item.ToString());

        if (properties.Length > 0)
        {
            writer.WriteLine("  - properties:");
            int n = 0;
            foreach (BlobItemProperty p in properties)
                writer.WriteLine($"  {++n}. {p.Name}={p.Value}");
        }

        if (contentMeta != null)
        {
            writer.WriteLine("  - content:");
            writer.WriteLine($"    - MIME type: {contentMeta.MimeType}");
            writer.WriteLine($"    - size: {contentMeta.Size}");
            writer.WriteLine($"    - hash: {contentMeta.Hash}");
            writer.WriteLine($"    - user: {contentMeta.UserId}");
            writer.WriteLine($"    - modified: {FormatDate(contentMeta.DateModified)}");
        }
    }

    protected override async Task<int> RunAsync(BlobApiClient client,
        GetInfoCommandSettings settings, CancellationToken cancel)
    {
        string id = settings.Id!;
        BlobItem? item = null;
        BlobItemProperty[] props = [];
        BlobItemContentMetaModel? meta = null;

        await AnsiConsole.Status().Spinner(Spinner.Known.Dots)
            .StartAsync("Loading item...", async ctx =>
            {
                item = await client.GetItemAsync(id, cancel);
                if (item == null) return;

                ctx.Status("Loading properties...");
                props = await client.GetPropertiesAsync(id, cancel);

                ctx.Status("Loading content metadata...");
                meta = await client.GetContentMetaAsync(id, cancel);
            });

        if (item == null)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Item not found: {id}[/]");
            return EXIT_NOT_FOUND;
        }

        if (string.IsNullOrEmpty(settings.OutputPath))
        {
            WriteRichItemInfo(item, props, meta);
        }
        else
        {
            await using StreamWriter writer = new(settings.OutputPath, false,
                new UTF8Encoding(false));
            WritePlainItemInfo(item, props, meta, writer);
            AnsiConsole.MarkupLineInterpolated(
                $"Info saved to [cyan]{settings.OutputPath}[/]");
        }
        return EXIT_OK;
    }
}

internal sealed class GetInfoCommandSettings : BlobCommandSettings
{
    [CommandArgument(0, "<ITEM_ID>")]
    [Description("The ID of the item to get info for")]
    public string? Id { get; set; }

    [CommandOption("-f|--file <FILE_PATH>")]
    [Description("The path to the output file (if not set, the output will " +
        "be displayed)")]
    public string? OutputPath { get; set; }
}
