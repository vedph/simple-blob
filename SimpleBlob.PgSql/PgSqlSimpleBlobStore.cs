using Fusi.Tools.Data;
using Npgsql;
using NpgsqlTypes;
using SimpleBlob.Core;
using SimpleBlob.Sql;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.PgSql;

/// <summary>
/// Simple BLOB store for PostgreSql. This store is thread-safe: each
/// operation uses its own pooled connection from the underlying data source.
/// </summary>
/// <seealso cref="SqlSimpleBlobStore" />
public sealed class PgSqlSimpleBlobStore : SqlSimpleBlobStore, ISimpleBlobStore
{
    private const string SCHEMA_RESOURCE = "SimpleBlob.PgSql.Assets.Schema.pgsql";

    private NpgsqlDataSource Source => (NpgsqlDataSource)DataSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="PgSqlSimpleBlobStore"/>
    /// class, creating and owning a data source for the specified connection
    /// string.
    /// </summary>
    /// <param name="connString">The connection string.</param>
    /// <exception cref="ArgumentNullException">connString</exception>
    public PgSqlSimpleBlobStore(string connString)
        : base(NpgsqlDataSource.Create(connString
            ?? throw new ArgumentNullException(nameof(connString))), true)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PgSqlSimpleBlobStore"/>
    /// class using the specified data source, which is not owned by this
    /// store (e.g. a data source registered as a service).
    /// </summary>
    /// <param name="dataSource">The data source.</param>
    /// <exception cref="ArgumentNullException">dataSource</exception>
    public PgSqlSimpleBlobStore(NpgsqlDataSource dataSource)
        : base(dataSource, false)
    {
    }

    /// <summary>
    /// Gets the code for the store schema.
    /// </summary>
    /// <returns>Code.</returns>
    public string GetSchema() => GetDDL();

    /// <summary>
    /// Gets the DDL code for this store.
    /// </summary>
    /// <returns>SQL code.</returns>
    public static string GetDDL()
    {
        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(SCHEMA_RESOURCE)
            ?? throw new InvalidOperationException(
                "Embedded resource not found: " + SCHEMA_RESOURCE);
        using StreamReader reader = new(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static DateTime UtcNow() =>
        // PostgreSQL timestamps have microsecond precision
        new(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);

    private static bool IsForeignKeyViolation(PostgresException ex) =>
        ex.SqlState == PostgresErrorCodes.ForeignKeyViolation;

    /// <summary>
    /// Checks whether the store is reachable.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if reachable.</returns>
    public async Task<bool> PingAsync(CancellationToken cancel = default)
    {
        try
        {
            await using NpgsqlCommand cmd = Source.CreateCommand("SELECT 1;");
            return await cmd.ExecuteScalarAsync(cancel) is not null;
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Gets the specified page of items.
    /// </summary>
    /// <param name="filter">The filter.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The page.</returns>
    /// <exception cref="ArgumentNullException">filter</exception>
    public async Task<DataPage<BlobItem>> GetItemsAsync(BlobItemFilter filter,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        await using NpgsqlConnection connection =
            await Source.OpenConnectionAsync(cancel);
        await using NpgsqlCommand cmd = connection.CreateCommand();
        ItemPageQuery query = ItemPageQueryBuilder.Build(filter, cmd);

        // total
        cmd.CommandText = query.Count;
        int total = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancel));
        if (total == 0)
        {
            return new DataPage<BlobItem>(filter.PageNumber,
                filter.PageSize, 0, []);
        }

        // page
        cmd.CommandText = query.Data;
        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(cancel);
        List<BlobItem> items = [];
        while (await reader.ReadAsync(cancel))
        {
            items.Add(new BlobItem
            {
                Id = reader.GetString(0),
                UserId = reader.GetString(1),
                DateModified = reader.GetDateTime(2)
            });
        }
        return new DataPage<BlobItem>(filter.PageNumber, filter.PageSize,
            total, items);
    }

    /// <summary>
    /// Adds or updates the specified item. Its last modified date is set
    /// to the current UTC date and time.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <exception cref="ArgumentNullException">item</exception>
    /// <exception cref="ArgumentException">item without ID</exception>
    public async Task AddItemAsync(BlobItem item,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrEmpty(item.Id, nameof(item));

        item.DateModified = UtcNow();

        // upsert: https://www.postgresql.org/docs/current/sql-insert.html#SQL-ON-CONFLICT
        await using NpgsqlCommand cmd = Source.CreateCommand(
            $"INSERT INTO {T_ITEM}(id,user_id,date_modified)\n" +
            "VALUES(@id,@user_id,@date_modified)\n" +
            "ON CONFLICT(id) DO UPDATE " +
            "SET user_id=EXCLUDED.user_id,date_modified=EXCLUDED.date_modified;");
        cmd.Parameters.AddWithValue("id", NpgsqlDbType.Varchar, item.Id);
        cmd.Parameters.AddWithValue("user_id", NpgsqlDbType.Varchar,
            item.UserId ?? "");
        cmd.Parameters.AddWithValue("date_modified", NpgsqlDbType.TimestampTz,
            item.DateModified);

        await cmd.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>
    /// Gets the item with the specified identifier.
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The item, or null if not found.</returns>
    /// <exception cref="ArgumentNullException">id</exception>
    public async Task<BlobItem?> GetItemAsync(string id,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        await using NpgsqlCommand cmd = Source.CreateCommand(
            $"SELECT user_id,date_modified FROM {T_ITEM} WHERE id=@id;");
        cmd.Parameters.AddWithValue("id", NpgsqlDbType.Varchar, id);

        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(
            CommandBehavior.SingleRow, cancel);
        if (!await reader.ReadAsync(cancel)) return null;
        return new BlobItem
        {
            Id = id,
            UserId = reader.GetString(0),
            DateModified = reader.GetDateTime(1)
        };
    }

    /// <summary>
    /// Deletes the item with the specified identifier, together with its
    /// content and properties.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if deleted, false if not found.</returns>
    /// <exception cref="ArgumentNullException">id</exception>
    public async Task<bool> DeleteItemAsync(string id,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        // content and properties are deleted in cascade
        await using NpgsqlCommand cmd = Source.CreateCommand(
            $"DELETE FROM {T_ITEM} WHERE id=@id;");
        cmd.Parameters.AddWithValue("id", NpgsqlDbType.Varchar, id);
        return await cmd.ExecuteNonQueryAsync(cancel) > 0;
    }

    /// <summary>
    /// Sets the content for the item with the specified identifier.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if set, false if item not found.</returns>
    /// <exception cref="ArgumentNullException">content</exception>
    /// <exception cref="ArgumentException">content without stream</exception>
    public async Task<bool> SetContentAsync(BlobItemContent content,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Content is null)
        {
            throw new ArgumentException("Content stream not set",
                nameof(content));
        }

        BufferedContent data = await ReadContentAsync(content.Content, cancel);
        content.Hash = data.Hash;
        content.Size = data.Size;
        content.DateModified = UtcNow();

        await using NpgsqlCommand cmd = Source.CreateCommand(
            $"INSERT INTO {T_CONT}(item_id,mime_type,hash,size," +
            "user_id,date_modified,content)\n" +
            "VALUES(@item_id,@mime_type,@hash,@size,@user_id,@date_modified," +
            "@content)\n" +
            "ON CONFLICT(item_id) DO UPDATE SET mime_type=EXCLUDED.mime_type," +
            "hash=EXCLUDED.hash,size=EXCLUDED.size,user_id=EXCLUDED.user_id," +
            "date_modified=EXCLUDED.date_modified,content=EXCLUDED.content;");

        cmd.Parameters.AddWithValue("item_id", NpgsqlDbType.Varchar,
            content.ItemId);
        cmd.Parameters.AddWithValue("mime_type", NpgsqlDbType.Varchar,
            content.MimeType ?? "");
        cmd.Parameters.AddWithValue("hash", NpgsqlDbType.Bigint, content.Hash);
        cmd.Parameters.AddWithValue("size", NpgsqlDbType.Bigint, content.Size);
        cmd.Parameters.AddWithValue("user_id", NpgsqlDbType.Varchar,
            content.UserId ?? "");
        cmd.Parameters.AddWithValue("date_modified", NpgsqlDbType.TimestampTz,
            content.DateModified);
        cmd.Parameters.Add(new NpgsqlParameter<ArraySegment<byte>>(
            "content", NpgsqlDbType.Bytea)
        {
            TypedValue = data.Data
        });

        try
        {
            await cmd.ExecuteNonQueryAsync(cancel);
            return true;
        }
        catch (PostgresException ex) when (IsForeignKeyViolation(ex))
        {
            // the item does not exist
            return false;
        }
    }

    /// <summary>
    /// Gets the content of the item with the specified identifier.
    /// When the full content is requested, it is streamed from the
    /// database: the connection is kept open until the returned content
    /// stream is disposed.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="metadataOnly">True to get only metadata without content.
    /// </param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The content, or null if not found.</returns>
    /// <exception cref="ArgumentNullException">id</exception>
    public async Task<BlobItemContent?> GetContentAsync(string id,
        bool metadataOnly, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        const string metaColumns = "mime_type,hash,size,user_id,date_modified";
        NpgsqlConnection connection = await Source.OpenConnectionAsync(cancel);
        NpgsqlCommand? cmd = null;
        NpgsqlDataReader? reader = null;
        try
        {
            cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT " + metaColumns +
                (metadataOnly ? "" : ",content") +
                $" FROM {T_CONT} WHERE item_id=@item_id;";
            cmd.Parameters.AddWithValue("item_id", NpgsqlDbType.Varchar, id);

            // sequential access allows streaming the content column
            reader = await cmd.ExecuteReaderAsync(metadataOnly
                ? CommandBehavior.SingleRow
                : CommandBehavior.SingleRow | CommandBehavior.SequentialAccess,
                cancel);
            if (!await reader.ReadAsync(cancel)) return null;

            BlobItemContent content = new()
            {
                ItemId = id,
                MimeType = reader.GetString(0),
                Hash = reader.GetInt64(1),
                Size = reader.GetInt64(2),
                UserId = reader.GetString(3),
                DateModified = reader.GetDateTime(4)
            };
            if (metadataOnly) return content;

            Stream data = await reader.IsDBNullAsync(5, cancel)
                ? new MemoryStream([], false)
                : await reader.GetStreamAsync(5, cancel);

            // the stream now owns reader, command and connection
            content.Content = new ResourceOwningStream(data,
                reader, cmd, connection);
            reader = null;
            cmd = null;
            connection = null!;
            return content;
        }
        finally
        {
            if (reader != null) await reader.DisposeAsync();
            if (cmd != null) await cmd.DisposeAsync();
            if (connection != null) await connection.DisposeAsync();
        }
    }

    /// <summary>
    /// Gets the properties of the item with the specified identifier.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Properties sorted by name and value.</returns>
    /// <exception cref="ArgumentNullException">id</exception>
    public async Task<IList<BlobItemProperty>> GetPropertiesAsync(string id,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        await using NpgsqlCommand cmd = Source.CreateCommand(
            $"SELECT id,name,value FROM {T_PROP}\n" +
            "WHERE item_id=@item_id ORDER BY name,value,id;");
        cmd.Parameters.AddWithValue("item_id", NpgsqlDbType.Varchar, id);

        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(cancel);
        List<BlobItemProperty> properties = [];
        while (await reader.ReadAsync(cancel))
        {
            properties.Add(new BlobItemProperty
            {
                Id = reader.GetInt32(0),
                ItemId = id,
                Name = reader.GetString(1),
                Value = reader.GetString(2)
            });
        }
        return properties;
    }

    private static async Task<bool> ItemExistsAsync(string id,
        NpgsqlConnection connection, NpgsqlTransaction tr,
        CancellationToken cancel)
    {
        // lock the item row so that it cannot be deleted while adding
        await using NpgsqlCommand cmd = new(
            $"SELECT 1 FROM {T_ITEM} WHERE id=@id FOR SHARE;", connection, tr);
        cmd.Parameters.AddWithValue("id", NpgsqlDbType.Varchar, id);
        return await cmd.ExecuteScalarAsync(cancel) is not null;
    }

    private static async Task DeletePropertiesAsync(string id,
        NpgsqlConnection connection, NpgsqlTransaction? tr,
        CancellationToken cancel)
    {
        await using NpgsqlCommand cmd = new(
            $"DELETE FROM {T_PROP} WHERE item_id=@item_id;", connection, tr);
        cmd.Parameters.AddWithValue("item_id", NpgsqlDbType.Varchar, id);
        await cmd.ExecuteNonQueryAsync(cancel);
    }

    private static async Task InsertPropertiesAsync(string id,
        IList<BlobItemProperty> properties,
        NpgsqlConnection connection, NpgsqlTransaction tr,
        CancellationToken cancel)
    {
        if (properties.Count == 0) return;

        // insert all the properties in a single statement
        await using NpgsqlCommand cmd = new(
            $"INSERT INTO {T_PROP}(item_id,name,value)\n" +
            "SELECT @item_id,n,v FROM UNNEST(@names,@values) AS t(n,v);",
            connection, tr);
        cmd.Parameters.AddWithValue("item_id", NpgsqlDbType.Varchar, id);
        cmd.Parameters.AddWithValue("names",
            NpgsqlDbType.Array | NpgsqlDbType.Varchar,
            properties.Select(p => p.Name ?? "").ToArray());
        cmd.Parameters.AddWithValue("values",
            NpgsqlDbType.Array | NpgsqlDbType.Varchar,
            properties.Select(p => p.Value ?? "").ToArray());
        await cmd.ExecuteNonQueryAsync(cancel);
    }

    private async Task<bool> WritePropertiesAsync(string id,
        IList<BlobItemProperty> properties, bool replace,
        CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(properties);

        await using NpgsqlConnection connection =
            await Source.OpenConnectionAsync(cancel);
        await using NpgsqlTransaction tr =
            await connection.BeginTransactionAsync(cancel);

        if (!await ItemExistsAsync(id, connection, tr, cancel)) return false;
        if (replace) await DeletePropertiesAsync(id, connection, tr, cancel);
        await InsertPropertiesAsync(id, properties, connection, tr, cancel);

        await tr.CommitAsync(cancel);
        return true;
    }

    /// <summary>
    /// Adds the properties.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="properties">The properties.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if added, false if target item not found.</returns>
    /// <exception cref="ArgumentNullException">id or properties</exception>
    public Task<bool> AddPropertiesAsync(string id,
        IList<BlobItemProperty> properties, CancellationToken cancel = default)
        => WritePropertiesAsync(id, properties, false, cancel);

    /// <summary>
    /// Sets the properties, replacing any existing ones.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="properties">The properties.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if set, false if target item not found.</returns>
    /// <exception cref="ArgumentNullException">id or properties</exception>
    public Task<bool> SetPropertiesAsync(string id,
        IList<BlobItemProperty> properties, CancellationToken cancel = default)
        => WritePropertiesAsync(id, properties, true, cancel);

    /// <summary>
    /// Deletes the properties.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <exception cref="ArgumentNullException">id</exception>
    public async Task DeletePropertiesAsync(string id,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        await using NpgsqlConnection connection =
            await Source.OpenConnectionAsync(cancel);
        await DeletePropertiesAsync(id, connection, null, cancel);
    }
}
