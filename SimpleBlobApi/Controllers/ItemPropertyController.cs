using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using SimpleBlob.Api.Models;
using SimpleBlob.Core;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlobApi.Controllers;

/// <summary>
/// Item's properties.
/// </summary>
/// <param name="store">The store.</param>
/// <param name="logger">The logger.</param>
[ApiController]
[Produces("application/json")]
public sealed class ItemPropertyController(ISimpleBlobStore store,
    ILogger<ItemPropertyController> logger) : ControllerBase
{
    private readonly ISimpleBlobStore _store = store
        ?? throw new ArgumentNullException(nameof(store));
    private readonly ILogger<ItemPropertyController> _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Gets the properties of the item with the specified ID.
    /// </summary>
    /// <param name="id">The item identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Array of properties (empty if none or item not found).
    /// </returns>
    [HttpGet("api/properties/{id}", Name = "GetProperties")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IList<BlobItemProperty>>> GetProperties(
        [FromRoute] string id, CancellationToken cancel)
    {
        return Ok(await _store.GetPropertiesAsync(id, cancel));
    }

    private async Task<IActionResult> WriteProperties(string id,
        BlobItemPropertiesModel model, bool replace, CancellationToken cancel)
    {
        if (model.ItemId != id)
        {
            ModelState.AddModelError(nameof(model.ItemId),
                "The body item ID does not match the route item ID");
            return ValidationProblem(ModelState);
        }

        IList<BlobItemProperty> props = model.ToProperties();
        bool found = replace
            ? await _store.SetPropertiesAsync(id, props, cancel)
            : await _store.AddPropertiesAsync(id, props, cancel);
        if (!found) return NotFound();

        _logger.LogInformation("{Count} properties of item {ItemId} " +
            "{Operation} by {UserName}", props.Count, id,
            replace ? "set" : "added", User.Identity?.Name);

        return CreatedAtRoute("GetProperties", new { id }, props);
    }

    /// <summary>
    /// Adds the specified properties to a BLOB item.
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="model">The model with item ID and properties. Its item
    /// ID must be equal to <paramref name="id"/>.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>201 with the added properties, 400 for invalid data, or 404
    /// if the item was not found.</returns>
    [HttpPost("api/properties/{id}/add")]
    [Authorize(Roles = ApiRoles.Writers)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> AddProperties([FromRoute] string id,
        [FromBody] BlobItemPropertiesModel model, CancellationToken cancel)
        => WriteProperties(id, model, false, cancel);

    /// <summary>
    /// Sets the specified properties for a BLOB item, replacing all its
    /// existing properties.
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="model">The model with item ID and properties. Its item
    /// ID must be equal to <paramref name="id"/>.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>201 with the set properties, 400 for invalid data, or 404
    /// if the item was not found.</returns>
    [HttpPost("api/properties/{id}/set")]
    [Authorize(Roles = ApiRoles.Writers)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> SetProperties([FromRoute] string id,
        [FromBody] BlobItemPropertiesModel model, CancellationToken cancel)
        => WriteProperties(id, model, true, cancel);

    /// <summary>
    /// Deletes all the properties of the BLOB item with the specified ID.
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    [HttpDelete("api/properties/{id}")]
    [Authorize(Roles = ApiRoles.Writers)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteProperties([FromRoute] string id,
        CancellationToken cancel)
    {
        await _store.DeletePropertiesAsync(id, cancel);
        _logger.LogInformation("Properties of item {ItemId} deleted by " +
            "{UserName}", id, User.Identity?.Name);
        return NoContent();
    }
}
