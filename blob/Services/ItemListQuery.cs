using SimpleBlob.Cli.Commands;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// Builder for the items list query string.
/// </summary>
internal static class ItemListQuery
{
    private const string DATE_FORMAT = "yyyy-MM-ddTHH:mm:ss";

    /// <summary>
    /// Builds the query string for the items list (without the initial
    /// <c>?</c>) from the specified settings.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="pageNumber">The page number to get, or null to use
    /// the one in <paramref name="settings"/>.</param>
    /// <returns>Query string.</returns>
    /// <exception cref="ArgumentNullException">settings</exception>
    public static string Build(ItemListSettings settings, int? pageNumber = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        List<KeyValuePair<string, string>> query =
        [
            new("PageNumber", (pageNumber ?? settings.PageNumber)
                .ToString(CultureInfo.InvariantCulture)),
            new("PageSize", settings.PageSize
                .ToString(CultureInfo.InvariantCulture))
        ];

        if (!string.IsNullOrEmpty(settings.Id))
            query.Add(new("Id", settings.Id));

        if (!string.IsNullOrEmpty(settings.MimeType))
            query.Add(new("MimeType", settings.MimeType));

        if (settings.MinDateModified.HasValue)
        {
            query.Add(new("MinDateModified", settings.MinDateModified.Value
                .ToString(DATE_FORMAT, CultureInfo.InvariantCulture)));
        }
        if (settings.MaxDateModified.HasValue)
        {
            query.Add(new("MaxDateModified", settings.MaxDateModified.Value
                .ToString(DATE_FORMAT, CultureInfo.InvariantCulture)));
        }

        if (settings.MinSize > 0)
        {
            query.Add(new("MinSize",
                settings.MinSize.ToString(CultureInfo.InvariantCulture)));
        }
        if (settings.MaxSize > 0)
        {
            query.Add(new("MaxSize",
                settings.MaxSize.ToString(CultureInfo.InvariantCulture)));
        }

        if (!string.IsNullOrEmpty(settings.LastUserId))
            query.Add(new("UserId", settings.LastUserId));

        if (!string.IsNullOrEmpty(settings.Properties))
            query.Add(new("Properties", settings.Properties));

        return string.Join('&', query.Select(p =>
            Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
    }
}
