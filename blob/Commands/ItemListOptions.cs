using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.ComponentModel;

namespace SimpleBlob.Cli.Commands;

/// <summary>
/// Settings for commands filtering items.
/// </summary>
internal class ItemListSettings : BlobCommandSettings
{
    [CommandOption("-n|--pagenr <NUMBER>")]
    [Description("The page number (1-N)")]
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    [CommandOption("-z|--pagesz <SIZE>")]
    [Description("The page size (1-100)")]
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;

    [CommandOption("-i|--id <ITEM_ID>")]
    [Description("The ID filter (wildcards ? and *)")]
    public string? Id { get; set; }

    [CommandOption("-t|-m|--mime <MIME_TYPE>")]
    [Description("The MIME type")]
    public string? MimeType { get; set; }

    [CommandOption("--datemin <DATE>")]
    [Description("The minimum last-modified date (UTC)")]
    public DateTime? MinDateModified { get; set; }

    [CommandOption("--datemax <DATE>")]
    [Description("The maximum last-modified date (UTC)")]
    public DateTime? MaxDateModified { get; set; }

    [CommandOption("--szmin <SIZE>")]
    [Description("The minimum size in bytes")]
    public long MinSize { get; set; }

    [CommandOption("--szmax <SIZE>")]
    [Description("The maximum size in bytes")]
    public long MaxSize { get; set; }

    [CommandOption("-l|--lastuser <USER_NAME>")]
    [Description("The last user who modified the item or its content")]
    public string? LastUserId { get; set; }

    [CommandOption("--props <PROPERTIES>")]
    [Description("The properties to match (comma-separated name=value)")]
    public string? Properties { get; set; }

    public override ValidationResult Validate()
    {
        if (PageNumber < 1)
            return ValidationResult.Error("Page number must be at least 1");
        if (PageSize is < 1 or > 100)
            return ValidationResult.Error("Page size must be between 1 and 100");
        if (MinSize < 0 || MaxSize < 0)
            return ValidationResult.Error("Sizes cannot be negative");
        return base.Validate();
    }
}
