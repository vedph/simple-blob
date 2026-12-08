using Fusi.Tools.Data;
using SimpleBlob.Api.Models;
using SimpleBlob.Core;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// Client for the BLOB API.
/// </summary>
internal sealed class BlobApiClient : IDisposable
{
    private static readonly JsonSerializerOptions _json = JsonSerializerOptions.Web;
    private readonly HttpClient _http;

    /// <summary>
    /// Initializes a new instance of the <see cref="BlobApiClient"/> class.
    /// </summary>
    /// <param name="apiRootUri">The API root URI (e.g.
    /// <c>http://localhost:2418/api/</c>).</param>
    /// <param name="token">The bearer token.</param>
    /// <param name="timeout">The requests timeout.</param>
    /// <exception cref="ArgumentNullException">apiRootUri or token</exception>
    public BlobApiClient(string apiRootUri, string token, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(apiRootUri);
        ArgumentNullException.ThrowIfNull(token);

        _http = new HttpClient
        {
            BaseAddress = new Uri(apiRootUri.EndsWith('/')
                ? apiRootUri : apiRootUri + "/"),
            Timeout = timeout
        };
        _http.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>
    /// Escapes the specified item ID for use in a URI path segment.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <returns>Escaped ID.</returns>
    internal static string Escape(string id) => Uri.EscapeDataString(id);

    private static async Task<string> ReadErrorAsync(
        HttpResponseMessage response, CancellationToken cancel)
    {
        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancel);
        }
        catch (Exception)
        {
            return response.ReasonPhrase ?? "";
        }
        if (string.IsNullOrWhiteSpace(body)) return response.ReasonPhrase ?? "";

        // problem details (RFC 9457) with optional validation errors
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            JsonElement root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                string? title = root.TryGetProperty("title", out var t)
                    ? t.GetString() : null;
                string? detail = root.TryGetProperty("detail", out var d)
                    ? d.GetString() : null;
                string message = string.Join(": ",
                    new[] { title, detail }.Where(s => !string.IsNullOrEmpty(s)));

                if (root.TryGetProperty("errors", out var errors) &&
                    errors.ValueKind == JsonValueKind.Object)
                {
                    message += " " + string.Join("; ", errors.EnumerateObject()
                        .Select(e => $"{e.Name}: " + string.Join(" ",
                            e.Value.ValueKind == JsonValueKind.Array
                            ? e.Value.EnumerateArray().Select(v => v.ToString())
                            : [e.Value.ToString()])));
                }
                if (message.Trim().Length > 0) return message.Trim();
            }
        }
        catch (JsonException)
        {
            // not JSON
        }
        return body.Length > 500 ? body[..500] + "..." : body;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response,
        CancellationToken cancel)
    {
        if (response.IsSuccessStatusCode) return;
        throw new BlobApiException(response.StatusCode,
            await ReadErrorAsync(response, cancel));
    }

    private async Task<T?> GetJsonOrDefaultAsync<T>(string uri,
        CancellationToken cancel) where T : class
    {
        using HttpResponseMessage response = await _http.GetAsync(uri, cancel);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        await EnsureSuccessAsync(response, cancel);
        return await response.Content.ReadFromJsonAsync<T>(_json, cancel);
    }

    /// <summary>
    /// Gets a page of items.
    /// </summary>
    /// <param name="query">The query string (see <see cref="ItemListQuery"/>).
    /// </param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Page.</returns>
    public async Task<DataPage<BlobItem>> GetItemsAsync(string query,
        CancellationToken cancel = default)
    {
        using HttpResponseMessage response = await _http.GetAsync(
            "items?" + query, cancel);
        await EnsureSuccessAsync(response, cancel);
        return await response.Content.ReadFromJsonAsync<DataPage<BlobItem>>(
            _json, cancel) ?? new DataPage<BlobItem>(1, 1, 0, []);
    }

    /// <summary>
    /// Gets the item with the specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Item or null if not found.</returns>
    public Task<BlobItem?> GetItemAsync(string id,
        CancellationToken cancel = default)
        => GetJsonOrDefaultAsync<BlobItem>($"items/{Escape(id)}", cancel);

    /// <summary>
    /// Adds or updates the item with the specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="cancel">The cancellation token.</param>
    public async Task AddItemAsync(string id, CancellationToken cancel = default)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(
            "items", new BlobItemModel { Id = id }, _json, cancel);
        await EnsureSuccessAsync(response, cancel);
    }

    /// <summary>
    /// Deletes the item with the specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if deleted, false if not found.</returns>
    public async Task<bool> DeleteItemAsync(string id,
        CancellationToken cancel = default)
    {
        using HttpResponseMessage response = await _http.DeleteAsync(
            $"items/{Escape(id)}", cancel);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        await EnsureSuccessAsync(response, cancel);
        return true;
    }

    /// <summary>
    /// Gets the properties of the item with the specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Properties.</returns>
    public async Task<BlobItemProperty[]> GetPropertiesAsync(string id,
        CancellationToken cancel = default)
        => await GetJsonOrDefaultAsync<BlobItemProperty[]>(
            $"properties/{Escape(id)}", cancel) ?? [];

    /// <summary>
    /// Adds or sets the properties of the item with the specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="properties">The properties.</param>
    /// <param name="replace">True to replace all the existing properties.
    /// </param>
    /// <param name="cancel">The cancellation token.</param>
    /// <exception cref="BlobApiException">Error, including item not found.
    /// </exception>
    public async Task WritePropertiesAsync(string id,
        BlobItemPropertyModel[] properties, bool replace,
        CancellationToken cancel = default)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(
            $"properties/{Escape(id)}/{(replace ? "set" : "add")}",
            new BlobItemPropertiesModel
            {
                ItemId = id,
                Properties = properties
            }, _json, cancel);
        await EnsureSuccessAsync(response, cancel);
    }

    /// <summary>
    /// Gets the content metadata of the item with the specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Metadata or null if the item has no content.</returns>
    public Task<BlobItemContentMetaModel?> GetContentMetaAsync(string id,
        CancellationToken cancel = default)
        => GetJsonOrDefaultAsync<BlobItemContentMetaModel>(
            $"contents/{Escape(id)}/meta", cancel);

    /// <summary>
    /// Downloads the content of the item with the specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="target">The target stream.</param>
    /// <param name="progress">The optional progress reporter, receiving
    /// the count of bytes read so far.</param>
    /// <param name="onLength">The optional callback receiving the content
    /// length, when known, before the download starts.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The count of bytes downloaded.</returns>
    /// <exception cref="BlobApiException">Error, including not found.
    /// </exception>
    public async Task<long> DownloadContentAsync(string id, Stream target,
        IProgress<long>? progress = null, Action<long>? onLength = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(target);

        using HttpResponseMessage response = await _http.GetAsync(
            $"contents/{Escape(id)}", HttpCompletionOption.ResponseHeadersRead,
            cancel);
        await EnsureSuccessAsync(response, cancel);
        if (response.Content.Headers.ContentLength is long length)
            onLength?.Invoke(length);

        await using Stream source =
            await response.Content.ReadAsStreamAsync(cancel);
        byte[] buffer = new byte[ContentHash.BufferSize];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancel)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), cancel);
            total += read;
            progress?.Report(total);
        }
        return total;
    }

    /// <summary>
    /// Uploads the specified file as the content of the item with the
    /// specified ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="path">The file path.</param>
    /// <param name="mimeType">The MIME type.</param>
    /// <param name="progress">The optional progress reporter, receiving
    /// the count of bytes sent so far.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <exception cref="BlobApiException">Error, including item not found.
    /// </exception>
    public async Task UploadContentAsync(string id, string path,
        string mimeType, IProgress<long>? progress = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(mimeType);

        await using FileStream file = new(path, FileMode.Open, FileAccess.Read,
            FileShare.Read, ContentHash.BufferSize, FileOptions.Asynchronous);
        using MultipartFormDataContent form = [];
        form.Add(new StringContent(mimeType), "mimeType");
        form.Add(new StringContent(id), "id");

        StreamContent content = new(progress != null
            ? new ProgressStream(file, progress) : file, ContentHash.BufferSize);
        content.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
        form.Add(content, "file", Path.GetFileName(path));

        using HttpResponseMessage response = await _http.PostAsync(
            $"contents/{Escape(id)}", form, cancel);
        await EnsureSuccessAsync(response, cancel);
    }

    /// <summary>
    /// Disposes this client.
    /// </summary>
    public void Dispose() => _http.Dispose();
}

/// <summary>
/// An error returned by the BLOB API.
/// </summary>
/// <param name="statusCode">The HTTP status code.</param>
/// <param name="message">The error message.</param>
internal sealed class BlobApiException(HttpStatusCode statusCode,
    string message) : Exception(message)
{
    /// <summary>
    /// Gets the HTTP status code.
    /// </summary>
    public HttpStatusCode StatusCode { get; } = statusCode;
}
