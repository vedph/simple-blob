using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using SimpleBlob.Api.Models;
using SimpleBlob.Core;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlobApi.Controllers;

/// <summary>
/// Item's content.
/// </summary>
/// <param name="store">The store.</param>
/// <param name="logger">The logger.</param>
[ApiController]
public sealed class ItemContentController(ISimpleBlobStore store,
    ILogger<ItemContentController> logger) : ControllerBase
{
    private const int MAX_MIME_TYPE_LENGTH = 200;
    private const string DEFAULT_MIME_TYPE = "application/octet-stream";

    private readonly ISimpleBlobStore _store = store
        ?? throw new ArgumentNullException(nameof(store));
    private readonly ILogger<ItemContentController> _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    private static EntityTagHeaderValue GetETag(long hash) =>
        new($"\"{hash.ToString("x8", CultureInfo.InvariantCulture)}\"");

    /// <summary>
    /// Uploads the content of the BLOB item with the specified ID, replacing
    /// any existing content. The item must already exist.
    /// </summary>
    /// <param name="id">The BLOB item's identifier.</param>
    /// <param name="file">The form file to upload (form field <c>file</c>).
    /// </param>
    /// <param name="mimeType">The MIME type. If not specified, the content
    /// type of the uploaded file is used.</param>
    /// <param name="formId">The optional item's ID (form field <c>id</c>):
    /// if specified, it must be equal to <paramref name="id"/>.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>201 with content metadata; 400 for invalid data; 404 if
    /// the item does not exist.</returns>
    [Authorize(Roles = ApiRoles.Writers)]
    [HttpPost("api/contents/{id}")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BlobItemContentMetaModel>> UploadContent(
        [FromRoute] string id,
        // https://stackoverflow.com/questions/52294830/iformfile-is-always-null-when-receiving-file-from-console-app
        [FromForm(Name = "file")] IFormFile file,
        [FromForm] string? mimeType,
        [FromForm(Name = "id")] string? formId,
        CancellationToken cancel)
    {
        if (!string.IsNullOrEmpty(formId) && formId != id)
        {
            ModelState.AddModelError("id",
                "The form item ID does not match the route item ID");
            return ValidationProblem(ModelState);
        }

        if (string.IsNullOrWhiteSpace(mimeType))
        {
            mimeType = string.IsNullOrWhiteSpace(file.ContentType)
                ? DEFAULT_MIME_TYPE : file.ContentType;
        }
        if (mimeType.Length > MAX_MIME_TYPE_LENGTH)
        {
            ModelState.AddModelError(nameof(mimeType),
                $"MIME type too long (max {MAX_MIME_TYPE_LENGTH})");
            return ValidationProblem(ModelState);
        }

        await using var stream = file.OpenReadStream();
        BlobItemContent content = new()
        {
            ItemId = id,
            MimeType = mimeType,
            Content = stream,
            UserId = User.Identity?.Name ?? ""
        };
        if (!await _store.SetContentAsync(content, cancel))
        {
            _logger.LogWarning("Content upload for missing item {ItemId} " +
                "by {UserName}", id, content.UserId);
            return NotFound();
        }

        _logger.LogInformation("Content of item {ItemId} uploaded by " +
            "{UserName}: {MimeType}, {Size} B, hash {Hash}",
            id, content.UserId, content.MimeType, content.Size, content.Hash);

        return CreatedAtAction(nameof(DownloadContent), new { id },
            BlobItemContentMetaModel.FromContent(content));
    }

    /// <summary>
    /// Downloads the BLOB item's content. The response includes an ETag
    /// derived from the content hash, so that clients can use conditional
    /// requests (<c>If-None-Match</c>).
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Content, or 404 if not found.</returns>
    [Authorize]
    [HttpGet("api/contents/{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadContent([FromRoute] string id,
        CancellationToken cancel)
    {
        BlobItemContent? content = await _store.GetContentAsync(id, false,
            cancel);
        if (content?.Content == null) return NotFound();

        // the content is streamed from the database: the file result
        // disposes the stream (and thus its connection) when done
        Response.ContentLength = content.Size;
        return File(content.Content, content.MimeType,
            new DateTimeOffset(content.DateModified), GetETag(content.Hash));
    }

    /// <summary>
    /// Gets the BLOB item's content metadata.
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Metadata, or 404 if the item has no content.</returns>
    [Authorize]
    [HttpGet("api/contents/{id}/meta")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BlobItemContentMetaModel>> GetContentMetadata(
        [FromRoute] string id, CancellationToken cancel)
    {
        BlobItemContent? content = await _store.GetContentAsync(id, true,
            cancel);
        if (content == null) return NotFound();
        return Ok(BlobItemContentMetaModel.FromContent(content));
    }
}
