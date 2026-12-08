using Fusi.Tools.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using SimpleBlob.Api.Models;
using SimpleBlob.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlobApi.Controllers;

/// <summary>
/// Items.
/// </summary>
/// <param name="store">The store.</param>
/// <param name="logger">The logger.</param>
[ApiController]
[Produces("application/json")]
public sealed class ItemController(ISimpleBlobStore store,
    ILogger<ItemController> logger) : ControllerBase
{
    private readonly ISimpleBlobStore _store = store
        ?? throw new ArgumentNullException(nameof(store));
    private readonly ILogger<ItemController> _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Gets the items matching the specified filter.
    /// </summary>
    /// <param name="filter">The filter.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Page of matching items.</returns>
    [HttpGet("api/items")]
    [Authorize(Roles = ApiRoles.Browsers)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DataPage<BlobItem>>> GetItems(
        [FromQuery] BlobItemFilterModel filter, CancellationToken cancel)
    {
        return Ok(await _store.GetItemsAsync(filter.ToFilter(), cancel));
    }

    /// <summary>
    /// Adds or updates the specified item. The item's user and last
    /// modified date are set to the current user and date.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The item added or updated.</returns>
    [HttpPost("api/items")]
    [Authorize(Roles = ApiRoles.Writers)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BlobItem>> AddItem(
        [FromBody] BlobItemModel item, CancellationToken cancel)
    {
        BlobItem i = item.ToItem();
        i.UserId = User.Identity?.Name ?? "";
        await _store.AddItemAsync(i, cancel);

        _logger.LogInformation("Item {ItemId} saved by {UserName}",
            i.Id, i.UserId);

        return CreatedAtRoute("GetItem", new { id = i.Id }, i);
    }

    /// <summary>
    /// Gets the item with the specified ID.
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The item or 404 if not found.</returns>
    [HttpGet("api/items/{id}", Name = "GetItem")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BlobItem>> GetItem([FromRoute] string id,
        CancellationToken cancel)
    {
        BlobItem? item = await _store.GetItemAsync(id, cancel);
        if (item == null) return NotFound();
        return Ok(item);
    }

    /// <summary>
    /// Deletes the item with the specified ID, with its content and
    /// properties.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>204 if deleted, 404 if not found.</returns>
    [HttpDelete("api/items/{id}")]
    [Authorize(Roles = ApiRoles.Writers)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteItem([FromRoute] string id,
        CancellationToken cancel)
    {
        if (!await _store.DeleteItemAsync(id, cancel)) return NotFound();

        _logger.LogInformation("Item {ItemId} deleted by {UserName}",
            id, User.Identity?.Name);
        return NoContent();
    }
}
