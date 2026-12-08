using Serilog;
using Spectre.Console;
using System;
using System.Globalization;
using System.Net.Http;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// CLI helpers.
/// </summary>
internal static class CliHelper
{
    /// <summary>
    /// Shows the specified error, logging it.
    /// </summary>
    /// <param name="ex">The exception.</param>
    /// <param name="verbose">True to show exception details.</param>
    public static void ShowError(Exception ex, bool verbose = false)
    {
        Log.Error(ex, "Error: {Message}", ex.Message);

        switch (ex)
        {
            case BlobApiException api:
                AnsiConsole.MarkupLineInterpolated(
                    $"[red]API error {(int)api.StatusCode} ({api.StatusCode}):[/] {api.Message}");
                break;
            case HttpRequestException http:
                AnsiConsole.MarkupLineInterpolated(
                    $"[red]Connection error{(http.StatusCode.HasValue ? $" {(int)http.StatusCode}" : "")}:[/] {http.Message}");
                break;
            default:
                AnsiConsole.MarkupLineInterpolated($"[red]{ex.Message}[/]");
                break;
        }

        for (Exception? inner = ex.InnerException; inner != null;
            inner = inner.InnerException)
        {
            AnsiConsole.MarkupLineInterpolated($"  [red]- {inner.Message}[/]");
        }

        if (verbose) AnsiConsole.WriteException(ex);
    }

    /// <summary>
    /// Parses a separator specified in the command line. This must be a
    /// single character, or one of the escapes <c>\t</c> or <c>tab</c>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The separator character.</returns>
    /// <exception cref="ArgumentException">Invalid separator.</exception>
    public static char ParseSeparator(string? text) => text switch
    {
        null or "" => ',',
        "\\t" or "tab" or "TAB" => '\t',
        { Length: 1 } when text[0] < 128 && text[0] is not '"' and
            not '\r' and not '\n' => text[0],
        _ => throw new ArgumentException(
            $"Invalid separator \"{text}\": use a single ASCII character " +
            "or \\t for tab")
    };

    /// <summary>
    /// Formats the specified size in bytes for display.
    /// </summary>
    /// <param name="size">The size.</param>
    /// <returns>Formatted size, e.g. <c>1.5 MB</c>.</returns>
    public static string FormatSize(long size)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = size;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return unit == 0
            ? $"{size} B"
            : value.ToString("0.#", CultureInfo.InvariantCulture) + " " +
              units[unit];
    }
}
