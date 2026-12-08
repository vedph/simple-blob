using Fusi.Cli.Auth.Services;
using Fusi.Tools.Data;
using Serilog;
using SimpleBlob.Cli.Services;
using SimpleBlob.Core;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Download items command.
/// </summary>
/// <param name="settings">The CLI settings.</param>
internal sealed class DownloadCommand(ICliAuthSettings settings)
    : BlobCommandBase<DownloadCommandSettings>(settings)
{
    protected override string Title => "Download items";

    protected override string? ValidateSettings(DownloadCommandSettings settings)
    {
        if (settings.PageCount < 0) return "Pages limit cannot be negative";
        try
        {
            CliHelper.ParseSeparator(settings.MetaDelimiter);
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }

    private static string Shorten(string text, int max = 40) =>
        text.Length <= max ? text : "…" + text[^(max - 1)..];

    private static async Task DownloadItemAsync(BlobApiClient client,
        BlobItem item, string path, ProgressTask task, CancellationToken cancel)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        // download into a temporary file, so that a failed download never
        // leaves a truncated file
        string tmpPath = path + ".part";
        try
        {
            await using (FileStream output = new(tmpPath, FileMode.Create,
                FileAccess.Write, FileShare.None, ContentHash.BufferSize,
                FileOptions.Asynchronous))
            {
                await client.DownloadContentAsync(item.Id, output,
                    new SyncProgress<long>(n => task.Value = n),
                    length => task.MaxValue = Math.Max(length, 1),
                    cancel);
            }
            File.Move(tmpPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }
    }

    private static async Task SaveMetadataAsync(BlobApiClient client,
        BlobItem item, string path, CsvMetadataFile metaFile,
        CancellationToken cancel)
    {
        BlobItemProperty[] props = await client.GetPropertiesAsync(item.Id,
            cancel);
        List<KeyValuePair<string, string>> metadata =
            [.. props.Select(p => new KeyValuePair<string, string>(p.Name, p.Value))];
        if (!props.Any(p => p.Name == "id"))
            metadata.Add(new KeyValuePair<string, string>("id", item.Id));
        metaFile.Write(metadata, path);
    }

    protected override async Task<int> RunAsync(BlobApiClient client,
        DownloadCommandSettings settings, CancellationToken cancel)
    {
        string outputDir = Path.GetFullPath(settings.OutputDir!);
        CsvMetadataFile metaFile = new()
        {
            Separator = CliHelper.ParseSeparator(settings.MetaDelimiter)
        };

        // first page
        DataPage<BlobItem> page = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Fetching items...", _ => client.GetItemsAsync(
                ItemListQuery.Build(settings), cancel));
        if (page.Total == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No matching items.[/]");
            return EXIT_OK;
        }

        int firstPage = settings.PageNumber;
        int lastPage = settings.PageCount > 0
            ? Math.Min(firstPage + settings.PageCount - 1, page.PageCount)
            : page.PageCount;
        int expected = Math.Max(0, Math.Min(
            page.Total - ((firstPage - 1) * settings.PageSize),
            (lastPage - firstPage + 1) * settings.PageSize));

        AnsiConsole.MarkupLineInterpolated(
            $"Matching items: [yellow]{page.Total}[/], downloading [yellow]{expected}[/] from page(s) {firstPage}-{lastPage} into [cyan]{outputDir}[/]");
        Directory.CreateDirectory(outputDir);

        int downloaded = 0, noContent = 0;
        long bytes = 0;
        Stopwatch stopwatch = Stopwatch.StartNew();

        await AnsiConsole.Progress()
            .AutoClear(true)
            .HideCompleted(true)
            .Columns(
                new TaskDescriptionColumn { Alignment = Justify.Left },
                new ProgressBarColumn(),
                new PercentageColumn(),
                new DownloadedColumn(),
                new TransferSpeedColumn(),
                new SpinnerColumn())
            .StartAsync(async ctx =>
            {
                ProgressTask overall = ctx.AddTask("[green]items[/]",
                    maxValue: Math.Max(expected, 1));

                for (int pageNr = firstPage; pageNr <= lastPage; pageNr++)
                {
                    if (pageNr > firstPage)
                    {
                        page = await client.GetItemsAsync(
                            ItemListQuery.Build(settings, pageNr), cancel);
                    }

                    foreach (BlobItem item in page.Items)
                    {
                        string path = ItemPaths.GetSafeFilePath(outputDir,
                            item.Id, settings.IdDelimiter);
                        ProgressTask task = ctx.AddTask(
                            Markup.Escape(Shorten(item.Id)), maxValue: 1);
                        try
                        {
                            await DownloadItemAsync(client, item, path, task,
                                cancel);
                            await SaveMetadataAsync(client, item,
                                path + settings.MetaExtension, metaFile, cancel);

                            downloaded++;
                            bytes += new FileInfo(path).Length;
                            Log.Information("Downloaded {ItemId} to {Path}",
                                item.Id, path);
                            AnsiConsole.MarkupLineInterpolated(
                                $"[green]✓[/] [cyan]{item.Id}[/] [grey]→ {path}[/]");
                        }
                        catch (BlobApiException ex) when
                            (ex.StatusCode == HttpStatusCode.NotFound)
                        {
                            // item without content
                            noContent++;
                            Log.Warning("Item {ItemId} has no content",
                                item.Id);
                            AnsiConsole.MarkupLineInterpolated(
                                $"[yellow]-[/] [cyan]{item.Id}[/] [yellow](no content)[/]");
                        }
                        finally
                        {
                            task.Value = task.MaxValue;
                            task.StopTask();
                            overall.Increment(1);
                        }
                    }
                }
                overall.Value = overall.MaxValue;
            });

        stopwatch.Stop();
        Table summary = new Table()
            .Border(TableBorder.Rounded)
            .Title("download summary")
            .AddColumn("[bold]downloaded[/]")
            .AddColumn("[bold]no content[/]")
            .AddColumn("[bold]size[/]")
            .AddColumn("[bold]time[/]");
        summary.AddRow(
            $"[green]{downloaded}[/]",
            noContent > 0 ? $"[yellow]{noContent}[/]" : "0",
            CliHelper.FormatSize(bytes),
            stopwatch.Elapsed.ToString(@"hh\:mm\:ss"));
        AnsiConsole.Write(summary);

        return EXIT_OK;
    }
}

internal sealed class DownloadCommandSettings : ItemListSettings
{
    [CommandArgument(0, "<OUTPUT_DIR>")]
    [Description("The output directory")]
    public string? OutputDir { get; set; }

    [CommandOption("--pages <LIMIT>")]
    [Description("The maximum count of pages to fetch (0=all)")]
    public int PageCount { get; set; }

    [CommandOption("-e|--meta <EXTENSION>")]
    [Description("The extension appended to the content filename " +
        "to represent its metadata in a correspondent file")]
    [DefaultValue(".meta")]
    public string MetaExtension { get; set; } = ".meta";

    [CommandOption("--metasep <SEPARATOR>")]
    [Description("The separator used in delimited metadata files " +
        "(a single character, or \\t for tab)")]
    [DefaultValue(",")]
    public string MetaDelimiter { get; set; } = ",";

    [CommandOption("--idsep <SEPARATOR>")]
    [Description("The conventional separator used in BLOB IDs " +
        "for virtual folders")]
    [DefaultValue("|")]
    public string IdDelimiter { get; set; } = "|";
}
