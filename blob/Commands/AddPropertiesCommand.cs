using Fusi.Cli.Auth.Services;
using Serilog;
using SimpleBlob.Api.Models;
using SimpleBlob.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Add properties command.
/// </summary>
/// <param name="settings">The CLI settings.</param>
internal sealed class AddPropertiesCommand(ICliAuthSettings settings)
    : BlobCommandBase<AddPropertiesCommandSettings>(settings)
{
    protected override string Title => "Add properties";
    protected override Color TitleColor => Color.Yellow;

    protected override string? ValidateSettings(
        AddPropertiesCommandSettings settings)
    {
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
    /// Parses a property argument in the form <c>name=value</c>.
    /// </summary>
    /// <param name="pair">The pair.</param>
    /// <returns>Property.</returns>
    internal static BlobItemPropertyModel ParseProperty(string pair)
    {
        int i = pair.IndexOf('=');
        return i == -1
            ? new BlobItemPropertyModel { Name = pair.Trim(), Value = "" }
            : new BlobItemPropertyModel
            {
                Name = pair[..i].Trim(),
                Value = pair[(i + 1)..]
            };
    }

    protected override async Task<int> RunAsync(BlobApiClient client,
        AddPropertiesCommandSettings settings, CancellationToken cancel)
    {
        string id = settings.Id!;
        List<BlobItemPropertyModel> props = [];

        // properties from file if any
        if (!string.IsNullOrEmpty(settings.MetaPath))
        {
            CsvMetadataFile file = new()
            {
                Separator = CliHelper.ParseSeparator(settings.MetaDelimiter)
            };
            foreach (var m in file.Read(settings.MetaPath))
                props.Add(new BlobItemPropertyModel { Name = m.Key, Value = m.Value });
        }

        // properties from command line if any
        foreach (string pair in settings.Properties)
        {
            BlobItemPropertyModel prop = ParseProperty(pair);
            if (prop.Name.Length > 0) props.Add(prop);
        }

        // no property to add is valid only when reset is true
        if (props.Count == 0 && !settings.IsResetEnabled)
        {
            AnsiConsole.MarkupLine("[yellow]No properties to add.[/]");
            return EXIT_OK;
        }

        if (props.Count > 0)
        {
            Table table = new Table()
                .Border(TableBorder.Rounded)
                .Title($"properties for {Markup.Escape(id)}")
                .AddColumn("[bold]name[/]")
                .AddColumn("[bold]value[/]");
            foreach (BlobItemPropertyModel p in props)
            {
                table.AddRow(new Text(p.Name, new Style(Color.Cyan1)),
                    new Text(p.Value ?? "", new Style(Color.Yellow)));
            }
            AnsiConsole.Write(table);
        }

        try
        {
            await AnsiConsole.Status().Spinner(Spinner.Known.Dots)
                .StartAsync(settings.IsResetEnabled
                    ? "Setting properties..." : "Adding properties...",
                    _ => client.WritePropertiesAsync(id, [.. props],
                        settings.IsResetEnabled, cancel));
        }
        catch (BlobApiException ex) when
            (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Item not found: {id}[/]");
            return EXIT_NOT_FOUND;
        }

        Log.Information("{Count} properties {Operation} for {ItemId}",
            props.Count, settings.IsResetEnabled ? "set" : "added", id);
        if (settings.IsResetEnabled)
        {
            AnsiConsole.MarkupLineInterpolated(
                $"[green]Properties of[/] [cyan]{id}[/] [green]replaced with {props.Count} property(ies)[/]");
        }
        else
        {
            AnsiConsole.MarkupLineInterpolated(
                $"[green]{props.Count} property(ies) added to[/] [cyan]{id}[/]");
        }
        return EXIT_OK;
    }
}

internal sealed class AddPropertiesCommandSettings : BlobCommandSettings
{
    [CommandArgument(0, "<ITEM_ID>")]
    [Description("The item ID")]
    public string? Id { get; set; }

    [CommandArgument(1, "[PROPERTY]")]
    [Description("The property name=value (repeatable)")]
    public string[] Properties { get; set; } = [];

    [CommandOption("-r|--reset")]
    [Description("Clear all the properties before adding the new ones")]
    public bool IsResetEnabled { get; set; }

    [CommandOption("-f|--file <METADATA_PATH>")]
    [Description("The delimited metadata file to load properties from")]
    public string? MetaPath { get; set; }

    [CommandOption("--metasep <SEPARATOR>")]
    [Description("The separator used in delimited metadata files " +
        "(a single character, or \\t for tab)")]
    [DefaultValue(",")]
    public string MetaDelimiter { get; set; } = ",";
}
