using Fusi.Cli.Auth.Services;
using Serilog;
using SimpleBlob.Api.Models;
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
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Upload files command.
/// </summary>
/// <param name="settings">The CLI settings.</param>
internal sealed class UploadCommand(ICliAuthSettings settings)
    : BlobCommandBase<UploadCommandSettings>(settings)
{
    protected override string Title => "Upload files";
    protected override Color TitleColor => Color.Yellow;

    /// <summary>
    /// A file to upload.
    /// </summary>
    internal sealed record UploadEntry(string Path, string RelativePath,
        string Id, string MimeType, long Size, string? MetaPath,
        IList<KeyValuePair<string, string>>? Metadata);

    protected override string? ValidateSettings(UploadCommandSettings settings)
    {
        if (!Directory.Exists(settings.InputDir))
            return $"Input directory not found: {settings.InputDir}";
        if (!string.IsNullOrEmpty(settings.MimeTypeList) &&
            !File.Exists(settings.MimeTypeList))
        {
            return $"MIME types list not found: {settings.MimeTypeList}";
        }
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

    /// <summary>
    /// Determines whether the specified file must be skipped, being a
    /// metadata file or having an excluded extension.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="settings">The settings.</param>
    /// <returns>True to skip.</returns>
    internal static bool IsSkipped(string path, UploadCommandSettings settings)
    {
        string ext = Path.GetExtension(path);

        // metadata files
        if (!string.IsNullOrEmpty(settings.MetaSuffix))
        {
            if (path.EndsWith(settings.MetaSuffix,
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        else if (!string.IsNullOrEmpty(settings.MetaPrefix))
        {
            if (Path.GetFileNameWithoutExtension(path).EndsWith(
                settings.MetaPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        else if (!string.IsNullOrEmpty(settings.MetaExtension) &&
            string.Equals(ext, settings.MetaExtension,
            StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // excluded extensions
        return settings.ExcludedExtensions?.Any(e => string.Equals(
            e.StartsWith('.') ? e : "." + e, ext,
            StringComparison.OrdinalIgnoreCase)) == true;
    }

    private static List<UploadEntry> Plan(UploadCommandSettings settings,
        MimeTypeMap typeMap, CsvMetadataFile metaFile, List<string> errors)
    {
        List<UploadEntry> entries = [];
        string inputDir = settings.InputDir!;

        foreach (string path in FileEnumerator.Enumerate(inputDir,
            settings.FileMask!, settings.IsRegexMask, settings.IsRecursive))
        {
            if (IsSkipped(path, settings)) continue;

            // metadata if any
            IList<KeyValuePair<string, string>>? metadata = null;
            string? metaPath = ItemPaths.GetMetadataPath(path,
                settings.MetaExtension, settings.MetaPrefix,
                settings.MetaSuffix);
            if (metaPath != null && File.Exists(metaPath))
            {
                try
                {
                    metadata = metaFile.Read(metaPath);
                }
                catch (Exception ex)
                {
                    errors.Add($"Invalid metadata file {metaPath}: {ex.Message}");
                    continue;
                }
            }
            else
            {
                metaPath = null;
            }

            // ID from metadata, or from the relative path
            string relPath = Path.GetRelativePath(inputDir, path);
            string id = metadata?.FirstOrDefault(m => m.Key == "id").Value
                is string metaId && metaId.Length > 0
                ? metaId
                : ItemPaths.GetItemId(relPath, settings.IdDelimiter);
            if (!BlobItemModel.IsValidId(id))
            {
                errors.Add($"Invalid ID \"{id}\" for {path}: IDs must have " +
                    "1-300 characters, without slashes or control characters");
                continue;
            }

            // MIME type
            string? mimeType = settings.MimeType;
            if (string.IsNullOrEmpty(mimeType))
            {
                mimeType = typeMap.GetType(Path.GetExtension(path));
                if (mimeType == null)
                {
                    errors.Add($"Unknown MIME type for {path} " +
                        "(use -t or -e to specify it)");
                    continue;
                }
            }

            entries.Add(new UploadEntry(path, relPath, id, mimeType,
                new FileInfo(path).Length, metaPath, metadata));
        }
        return entries;
    }

    private static void ShowPlan(IList<UploadEntry> entries)
    {
        Table table = new Table()
            .Border(TableBorder.Rounded)
            .Title("preflight: files to upload")
            .AddColumn(new TableColumn("[bold]#[/]").RightAligned())
            .AddColumn("[bold]ID[/]")
            .AddColumn("[bold]file[/]")
            .AddColumn("[bold]MIME type[/]")
            .AddColumn(new TableColumn("[bold]size[/]").RightAligned())
            .AddColumn(new TableColumn("[bold]props[/]").RightAligned());
        int n = 0;
        foreach (UploadEntry e in entries)
        {
            table.AddRow(
                new Text((++n).ToString(), new Style(Color.Grey)),
                new Text(e.Id, new Style(Color.Cyan1)),
                new Text(e.RelativePath),
                new Text(e.MimeType),
                new Text(CliHelper.FormatSize(e.Size)),
                new Text(e.Metadata?.Count.ToString() ?? "-"));
        }
        AnsiConsole.Write(table);
    }

    private static async Task<bool> IsUnchangedAsync(BlobApiClient client,
        UploadEntry entry, CancellationToken cancel)
    {
        BlobItemContentMetaModel? meta = await client.GetContentMetaAsync(
            entry.Id, cancel);
        return meta != null && meta.Size == entry.Size &&
            meta.Hash == await ContentHash.ComputeAsync(entry.Path, cancel);
    }

    private static string Shorten(string text, int max = 40) =>
        text.Length <= max ? text : "…" + text[^(max - 1)..];

    protected override async Task<int> RunAsync(BlobApiClient client,
        UploadCommandSettings settings, CancellationToken cancel)
    {
        MimeTypeMap typeMap = new();
        if (!string.IsNullOrEmpty(settings.MimeTypeList))
            typeMap.Load(settings.MimeTypeList);
        CsvMetadataFile metaFile = new()
        {
            Separator = CliHelper.ParseSeparator(settings.MetaDelimiter)
        };

        // preflight: collect files and check them all before uploading
        List<string> errors = [];
        List<UploadEntry> entries = AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .Start("Collecting files...",
                _ => Plan(settings, typeMap, metaFile, errors));

        if (errors.Count > 0)
        {
            foreach (string error in errors)
            {
                Log.Error("Upload preflight: {Error}", error);
                AnsiConsole.MarkupLineInterpolated($"[red]✗ {error}[/]");
            }
            AnsiConsole.MarkupLineInterpolated(
                $"[red]{errors.Count} error(s): nothing uploaded.[/]");
            return EXIT_ERROR;
        }
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No files to upload.[/]");
            return EXIT_OK;
        }

        long totalSize = entries.Sum(e => e.Size);
        AnsiConsole.MarkupLineInterpolated(
            $"Files to upload: [yellow]{entries.Count}[/] ({CliHelper.FormatSize(totalSize)})");

        if (settings.IsDryRun)
        {
            ShowPlan(entries);
            AnsiConsole.MarkupLine("[yellow]Preflight mode: nothing uploaded.[/]");
            return EXIT_OK;
        }

        int uploaded = 0, unchanged = 0;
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
                new RemainingTimeColumn(),
                new SpinnerColumn())
            .StartAsync(async ctx =>
            {
                ProgressTask overall = ctx.AddTask("[yellow]total[/]",
                    maxValue: Math.Max(totalSize, 1));
                long done = 0;

                foreach (UploadEntry entry in entries)
                {
                    ProgressTask task = ctx.AddTask(
                        Markup.Escape(Shorten(entry.Id)),
                        maxValue: Math.Max(entry.Size, 1));
                    try
                    {
                        // skip content if unchanged
                        bool skipContent = settings.IsCheckEnabled &&
                            await IsUnchangedAsync(client, entry, cancel);

                        await client.AddItemAsync(entry.Id, cancel);
                        if (entry.Metadata?.Count > 0)
                        {
                            await client.WritePropertiesAsync(entry.Id,
                                [.. entry.Metadata.Select(m =>
                                    new BlobItemPropertyModel
                                    {
                                        Name = m.Key,
                                        Value = m.Value
                                    })],
                                true, cancel);
                        }

                        if (skipContent)
                        {
                            unchanged++;
                            Log.Information("Unchanged {ItemId} from {Path}",
                                entry.Id, entry.Path);
                            AnsiConsole.MarkupLineInterpolated(
                                $"[grey]=[/] [cyan]{entry.Id}[/] [grey](content unchanged)[/]");
                        }
                        else
                        {
                            long start = done;
                            await client.UploadContentAsync(entry.Id,
                                entry.Path, entry.MimeType,
                                new SyncProgress<long>(n =>
                                {
                                    task.Value = n;
                                    overall.Value = start + n;
                                }), cancel);
                            uploaded++;
                            Log.Information("Uploaded {ItemId} from {Path} " +
                                "({MimeType}, {Size} B)", entry.Id, entry.Path,
                                entry.MimeType, entry.Size);
                            AnsiConsole.MarkupLineInterpolated(
                                $"[green]✓[/] [cyan]{entry.Id}[/] [grey]← {entry.RelativePath}[/]");
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        Log.Error(ex, "Error uploading {Path} as {ItemId}",
                            entry.Path, entry.Id);
                        AnsiConsole.MarkupLineInterpolated(
                            $"[red]✗[/] [cyan]{entry.Id}[/] [grey]← {entry.RelativePath}[/]");
                        throw;
                    }
                    finally
                    {
                        done += entry.Size;
                        overall.Value = done;
                        task.Value = task.MaxValue;
                        task.StopTask();
                    }
                }
                overall.Value = overall.MaxValue;
            });

        stopwatch.Stop();
        Table summary = new Table()
            .Border(TableBorder.Rounded)
            .Title("upload summary")
            .AddColumn("[bold]uploaded[/]")
            .AddColumn("[bold]unchanged[/]")
            .AddColumn("[bold]size[/]")
            .AddColumn("[bold]time[/]");
        summary.AddRow($"[green]{uploaded}[/]", unchanged.ToString(),
            CliHelper.FormatSize(totalSize),
            stopwatch.Elapsed.ToString(@"hh\:mm\:ss"));
        AnsiConsole.Write(summary);

        Log.Information("Upload complete: {Uploaded} uploaded, " +
            "{Unchanged} unchanged", uploaded, unchanged);
        return EXIT_OK;
    }
}

internal sealed class UploadCommandSettings : BlobCommandSettings
{
    [CommandArgument(0, "<INPUT_DIR>")]
    [Description("The input directory")]
    public string? InputDir { get; set; }

    [CommandArgument(1, "<FILE_MASK>")]
    [Description("The input files mask")]
    public string? FileMask { get; set; }

    [CommandOption("-x|--regex")]
    [Description("Use a regular expression pattern for the files mask")]
    public bool IsRegexMask { get; set; }

    [CommandOption("-r|--recurse")]
    [Description("Recurse subdirectories")]
    public bool IsRecursive { get; set; }

    [CommandOption("-t|--type <MIME_TYPE>")]
    [Description("The MIME type for all the files to upload")]
    public string? MimeType { get; set; }

    [CommandOption("-e|--extlist <TYPES_FILE_PATH>")]
    [Description("The list of common file extensions with their MIME types; " +
        "used when no MIME type is specified with -t")]
    public string? MimeTypeList { get; set; }

    [CommandOption("-m|--meta <EXTENSION>")]
    [Description("The extension to replace to that of the content filename " +
        "to build the correspondent metadata filename")]
    public string MetaExtension { get; set; } = "";

    [CommandOption("--metapfx <PREFIX>")]
    [Description("The prefix inserted before the content filename's extension " +
        "to build the correspondent metadata filename")]
    public string? MetaPrefix { get; set; }

    [CommandOption("--metasfx <SUFFIX>")]
    [Description("The suffix appended after the content filename's extension " +
        "to represent its metadata in a correspondent file")]
    public string? MetaSuffix { get; set; }

    [CommandOption("--metasep <SEPARATOR>")]
    [Description("The separator used in delimited metadata files " +
        "(a single character, or \\t for tab)")]
    [DefaultValue(",")]
    public string MetaDelimiter { get; set; } = ",";

    [CommandOption("--idsep <SEPARATOR>")]
    [Description("The conventional separator used in BLOB IDs for virtual folders")]
    [DefaultValue("|")]
    public string IdDelimiter { get; set; } = "|";

    [CommandOption("--noext <EXTENSION>")]
    [Description("The extension(s) to exclude from upload (e.g. .ini)")]
    public string[]? ExcludedExtensions { get; set; }

    [CommandOption("-c|--check")]
    [Description("Check for file change before uploading: unchanged contents " +
        "are not uploaded")]
    public bool IsCheckEnabled { get; set; }

    [CommandOption("-d|--preflight|--dry")]
    [Description("Preflight mode: show what would be uploaded, without " +
        "writing anything")]
    public bool IsDryRun { get; set; }
}
