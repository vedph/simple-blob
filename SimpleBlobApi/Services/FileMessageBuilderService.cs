using MessagingApi;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using System;
using System.IO;
using System.Text;

namespace SimpleBlobApi.Services;

/// <summary>
/// File-based message builder service. This service uses templates from
/// the <c>wwwroot/messages</c> folder in the content root path.
/// </summary>
/// <param name="options">The options.</param>
/// <param name="environment">The environment.</param>
public sealed class FileMessageBuilderService(MessagingOptions options,
    IHostEnvironment environment) : MessageBuilderServiceBase(options)
{
    private readonly string _messageDir = Path.Combine(
        (environment ?? throw new ArgumentNullException(nameof(environment)))
            .ContentRootPath, "wwwroot", "messages");

    /// <summary>
    /// Loads the template with the specified name.
    /// </summary>
    /// <param name="templateName">Name of the template.</param>
    /// <returns>Template text, or null if not found.</returns>
    protected override string? LoadTemplate(string templateName)
    {
        if (!Directory.Exists(_messageDir)) return null;

        // the physical file provider prevents access outside its root
        using PhysicalFileProvider provider = new(_messageDir);
        IFileInfo info = provider.GetFileInfo(templateName + ".html");
        if (!info.Exists) return null;

        using StreamReader reader = new(info.CreateReadStream(), Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
