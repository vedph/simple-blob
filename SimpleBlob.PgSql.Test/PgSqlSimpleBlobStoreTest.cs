using Fusi.Tools.Data;
using SimpleBlob.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace SimpleBlob.PgSql.Test;

[Collection(nameof(PgSqlCollection))]
public sealed class PgSqlSimpleBlobStoreTest : IAsyncDisposable
{
    private readonly PgSqlTestDatabase _db;
    private readonly PgSqlSimpleBlobStore _store;

    public PgSqlSimpleBlobStoreTest(PgSqlTestDatabase db)
    {
        _db = db;
        _store = new PgSqlSimpleBlobStore(db.ConnectionString);
    }

    public ValueTask DisposeAsync() => _store.DisposeAsync();

    private static CancellationToken Cancel =>
        TestContext.Current.CancellationToken;

    private void Init() => _db.Reset();

    #region Helpers
    // odd/1, even/2, odd/3, even/4, odd/5 (sorted: even/2, even/4, odd/1...)
    private static List<BlobItem> GetItems(int count) =>
        [.. Enumerable.Range(1, count).Select(n => new BlobItem
        {
            Id = (n % 2 != 0 ? "odd" : "even") + "/" + n,
            UserId = "zeus"
        })];

    private static List<BlobItemContent> GetContents(int count) =>
        [.. Enumerable.Range(1, count).Select(n => new BlobItemContent
        {
            ItemId = (n % 2 != 0 ? "odd" : "even") + "/" + n,
            UserId = "zeus",
            MimeType = n % 2 != 0 ? "text/plain" : "text/html",
            Content = new MemoryStream(Encoding.UTF8.GetBytes("Text nr." + n))
        })];

    private async Task AddItemsAsync(int count, bool content = false)
    {
        foreach (BlobItem item in GetItems(count))
            await _store.AddItemAsync(item, Cancel);
        if (!content) return;
        foreach (BlobItemContent c in GetContents(count))
            Assert.True(await _store.SetContentAsync(c, Cancel));
    }

    private Task<DataPage<BlobItem>> GetPageAsync(
        Action<BlobItemFilter>? configure = null)
    {
        BlobItemFilter filter = new() { PageNumber = 1, PageSize = 2 };
        configure?.Invoke(filter);
        return _store.GetItemsAsync(filter, Cancel);
    }

    private static void AssertPage(DataPage<BlobItem> page, int total,
        params string[] ids)
    {
        Assert.Equal(total, page.Total);
        Assert.Equal(ids, page.Items.Select(i => i.Id));
    }
    #endregion

    [Fact]
    public async Task Ping_Ok()
    {
        Init();
        Assert.True(await _store.PingAsync(Cancel));
    }

    #region Items
    [Fact]
    public async Task AddItem_NotExisting_Added()
    {
        Init();
        BlobItem item = new() { Id = "alpha/1", UserId = "zeus" };

        await _store.AddItemAsync(item, Cancel);

        BlobItem? item2 = await _store.GetItemAsync(item.Id, Cancel);
        Assert.NotNull(item2);
        Assert.Equal(item.Id, item2.Id);
        Assert.Equal(item.UserId, item2.UserId);
        Assert.Equal(item.DateModified, item2.DateModified);
        Assert.Equal(DateTimeKind.Utc, item2.DateModified.Kind);
    }

    [Fact]
    public async Task AddItem_Existing_Updated()
    {
        Init();
        BlobItem item = new() { Id = "alpha/1", UserId = "zeus" };
        await _store.AddItemAsync(item, Cancel);

        item.UserId = "hera";
        await _store.AddItemAsync(item, Cancel);

        BlobItem? item2 = await _store.GetItemAsync(item.Id, Cancel);
        Assert.NotNull(item2);
        Assert.Equal("hera", item2.UserId);
    }

    [Fact]
    public async Task GetItem_NotExisting_Null()
    {
        Init();
        Assert.Null(await _store.GetItemAsync("notexisting", Cancel));
    }

    [Fact]
    public async Task DeleteItem_NotExisting_False()
    {
        Init();
        Assert.False(await _store.DeleteItemAsync("notexisting", Cancel));
    }

    [Fact]
    public async Task DeleteItem_Existing_DeletedWithContentAndProps()
    {
        Init();
        await AddItemsAsync(1, true);
        await _store.AddPropertiesAsync("odd/1",
            [new BlobItemProperty { Name = "a", Value = "1" }], Cancel);

        Assert.True(await _store.DeleteItemAsync("odd/1", Cancel));

        Assert.Null(await _store.GetItemAsync("odd/1", Cancel));
        Assert.Null(await _store.GetContentAsync("odd/1", true, Cancel));
        Assert.Empty(await _store.GetPropertiesAsync("odd/1", Cancel));
    }
    #endregion

    #region GetItems
    [Fact]
    public async Task GetItems_NoFilterPage1_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(), 5, "even/2", "even/4");
    }

    [Fact]
    public async Task GetItems_NoFilterPage2_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(f => f.PageNumber = 2), 5,
            "odd/1", "odd/3");
    }

    [Fact]
    public async Task GetItems_Empty_Ok()
    {
        Init();
        AssertPage(await GetPageAsync(), 0);
    }

    [Fact]
    public async Task GetItems_IdWildcard_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(f => f.Id = "odd/*"), 3,
            "odd/1", "odd/3");
    }

    [Fact]
    public async Task GetItems_IdSingleCharWildcard_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(f => f.Id = "odd/?"), 3,
            "odd/1", "odd/3");
    }

    [Fact]
    public async Task GetItems_IdWithLikeChars_Escaped()
    {
        Init();
        await _store.AddItemAsync(new BlobItem { Id = "a_b", UserId = "z" },
            Cancel);
        await _store.AddItemAsync(new BlobItem { Id = "axb", UserId = "z" },
            Cancel);
        await _store.AddItemAsync(new BlobItem { Id = "100%", UserId = "z" },
            Cancel);

        // _ is literal, not a single-char wildcard
        AssertPage(await GetPageAsync(f => f.Id = "a_*"), 1, "a_b");
        AssertPage(await GetPageAsync(f => f.Id = "a_b"), 1, "a_b");
        // % is literal
        AssertPage(await GetPageAsync(f => f.Id = "1*%"), 1, "100%");
    }

    [Fact]
    public async Task GetItems_MimeType_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f => f.MimeType = "text/plain"), 3,
            "odd/1", "odd/3");
    }

    [Fact]
    public async Task GetItems_MinDateForAll_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(f =>
            f.MinDateModified = DateTime.UtcNow.AddHours(-3)), 5,
            "even/2", "even/4");
    }

    [Fact]
    public async Task GetItems_MinDateForNone_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(f =>
            f.MinDateModified = DateTime.UtcNow.AddHours(3)), 0);
    }

    [Fact]
    public async Task GetItems_MaxDateForAll_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(f =>
            f.MaxDateModified = DateTime.UtcNow.AddHours(3)), 5,
            "even/2", "even/4");
    }

    [Fact]
    public async Task GetItems_MaxDateForNone_Ok()
    {
        Init();
        await AddItemsAsync(5);
        AssertPage(await GetPageAsync(f =>
            f.MaxDateModified = DateTime.UtcNow.AddHours(-3)), 0);
    }

    [Fact]
    public async Task GetItems_MinSizeForAll_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f => f.MinSize = 1), 5,
            "even/2", "even/4");
    }

    [Fact]
    public async Task GetItems_MinSizeForNone_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f => f.MinSize = 1000), 0);
    }

    [Fact]
    public async Task GetItems_MaxSizeForAll_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f => f.MaxSize = 1000), 5,
            "even/2", "even/4");
    }

    [Fact]
    public async Task GetItems_MaxSizeForNone_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f => f.MaxSize = 1), 0);
    }

    [Fact]
    public async Task GetItems_UserIdForAll_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f => f.UserId = "zeus"), 5,
            "even/2", "even/4");
    }

    [Fact]
    public async Task GetItems_UserIdForNone_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f => f.UserId = "hera"), 0);
    }

    [Fact]
    public async Task GetItems_UserIdWithoutContent_Ok()
    {
        Init();
        // no content: the user filter must still match the item
        await AddItemsAsync(3);
        AssertPage(await GetPageAsync(f => f.UserId = "zeus"), 3,
            "even/2", "odd/1");
    }

    [Fact]
    public async Task GetItems_UserIdOfContentOnly_Ok()
    {
        Init();
        await AddItemsAsync(2);
        await _store.SetContentAsync(new BlobItemContent
        {
            ItemId = "odd/1",
            UserId = "hera",
            MimeType = "text/plain",
            Content = new MemoryStream([1])
        }, Cancel);

        AssertPage(await GetPageAsync(f => f.UserId = "hera"), 1, "odd/1");
    }

    [Fact]
    public async Task GetItems_MimeTypeAndUser_Ok()
    {
        Init();
        await AddItemsAsync(5, true);
        AssertPage(await GetPageAsync(f =>
        {
            f.MimeType = "text/html";
            f.UserId = "zeus";
        }), 2, "even/2", "even/4");
    }

    [Fact]
    public async Task GetItems_Properties_Ok()
    {
        Init();
        await AddItemsAsync(5);
        await _store.AddPropertiesAsync("odd/1",
        [
            new BlobItemProperty { Name = "author", Value = "Virgil" },
            new BlobItemProperty { Name = "lang", Value = "la" },
        ], Cancel);
        await _store.AddPropertiesAsync("odd/3",
            [new BlobItemProperty { Name = "author", Value = "Homer" }],
            Cancel);
        await _store.AddPropertiesAsync("even/2",
            [new BlobItemProperty { Name = "lang", Value = "en" }], Cancel);

        // exact value
        AssertPage(await GetPageAsync(f =>
            f.Properties = [new("author", "Homer")]), 1, "odd/3");
        // wildcard value
        AssertPage(await GetPageAsync(f =>
            f.Properties = [new("author", "V*")]), 1, "odd/1");
        // any value
        AssertPage(await GetPageAsync(f =>
            f.Properties = [new("author", "*")]), 2, "odd/1", "odd/3");
        // any of more properties, no duplicates
        AssertPage(await GetPageAsync(f =>
            f.Properties = [new("author", "*"), new("lang", "*")]), 3,
            "even/2", "odd/1");
        // combined with ID
        AssertPage(await GetPageAsync(f =>
        {
            f.Id = "odd/*";
            f.Properties = [new("lang", "*")];
        }), 1, "odd/1");
    }
    #endregion

    #region Content
    [Fact]
    public async Task SetContent_NoItem_False()
    {
        Init();
        Assert.False(await _store.SetContentAsync(new BlobItemContent
        {
            ItemId = "missing",
            MimeType = "text/plain",
            Content = new MemoryStream([1, 2])
        }, Cancel));
    }

    [Fact]
    public async Task SetContent_Ok_MetadataSet()
    {
        Init();
        await AddItemsAsync(1);
        byte[] data = Encoding.UTF8.GetBytes("123456789");
        BlobItemContent content = new()
        {
            ItemId = "odd/1",
            UserId = "zeus",
            MimeType = "text/plain",
            Content = new MemoryStream(data)
        };

        Assert.True(await _store.SetContentAsync(content, Cancel));
        Assert.Equal(9, content.Size);
        Assert.Equal(0xCBF43926, content.Hash);

        BlobItemContent? meta = await _store.GetContentAsync("odd/1", true,
            Cancel);
        Assert.NotNull(meta);
        Assert.Null(meta.Content);
        Assert.Equal("text/plain", meta.MimeType);
        Assert.Equal(9, meta.Size);
        Assert.Equal(0xCBF43926, meta.Hash);
        Assert.Equal("zeus", meta.UserId);
        Assert.Equal(content.DateModified, meta.DateModified);
    }

    [Fact]
    public async Task GetContent_NotExisting_Null()
    {
        Init();
        await AddItemsAsync(1);
        Assert.Null(await _store.GetContentAsync("odd/1", false, Cancel));
        Assert.Null(await _store.GetContentAsync("missing", true, Cancel));
    }

    [Fact]
    public async Task GetContent_Large_Streamed()
    {
        Init();
        await AddItemsAsync(1);
        byte[] data = new byte[3 * 1024 * 1024 + 7];
        new Random(7).NextBytes(data);
        await _store.SetContentAsync(new BlobItemContent
        {
            ItemId = "odd/1",
            MimeType = "application/octet-stream",
            Content = new MemoryStream(data)
        }, Cancel);

        BlobItemContent? content = await _store.GetContentAsync("odd/1",
            false, Cancel);

        Assert.NotNull(content);
        Assert.NotNull(content.Content);
        Assert.Equal(data.Length, content.Size);
        MemoryStream target = new();
        await using (content.Content)
        {
            await content.Content.CopyToAsync(target, Cancel);
        }
        Assert.True(data.AsSpan().SequenceEqual(target.ToArray()));
        Assert.Equal(ContentHash.Compute(data), content.Hash);
    }

    [Fact]
    public async Task GetContent_Disposed_ReleasesConnection()
    {
        Init();
        await AddItemsAsync(1, true);

        // more iterations than the default pool size: leaked connections
        // would exhaust the pool
        for (int i = 0; i < 120; i++)
        {
            BlobItemContent? content = await _store.GetContentAsync("odd/1",
                false, Cancel);
            Assert.NotNull(content?.Content);
            await content.Content.DisposeAsync();
        }
    }

    [Fact]
    public async Task SetContent_Existing_Replaced()
    {
        Init();
        await AddItemsAsync(1, true);
        await _store.SetContentAsync(new BlobItemContent
        {
            ItemId = "odd/1",
            UserId = "hera",
            MimeType = "application/json",
            Content = new MemoryStream("{}"u8.ToArray())
        }, Cancel);

        BlobItemContent? content = await _store.GetContentAsync("odd/1",
            false, Cancel);
        Assert.NotNull(content?.Content);
        await using (content.Content)
        {
            using StreamReader reader = new(content.Content);
            Assert.Equal("{}", await reader.ReadToEndAsync(Cancel));
        }
        Assert.Equal("application/json", content.MimeType);
        Assert.Equal("hera", content.UserId);
    }
    #endregion

    #region Properties
    [Fact]
    public async Task AddProperties_NoItem_False()
    {
        Init();
        Assert.False(await _store.AddPropertiesAsync("missing",
            [new BlobItemProperty { Name = "a", Value = "1" }], Cancel));
    }

    [Fact]
    public async Task AddProperties_Appended_Sorted()
    {
        Init();
        await AddItemsAsync(1);
        Assert.True(await _store.AddPropertiesAsync("odd/1",
        [
            new BlobItemProperty { Name = "b", Value = "2" },
            new BlobItemProperty { Name = "a", Value = "1" },
        ], Cancel));
        Assert.True(await _store.AddPropertiesAsync("odd/1",
            [new BlobItemProperty { Name = "a", Value = "0" }], Cancel));

        IList<BlobItemProperty> props = await _store.GetPropertiesAsync(
            "odd/1", Cancel);

        Assert.Equal(["a=0", "a=1", "b=2"],
            props.Select(p => $"{p.Name}={p.Value}"));
        Assert.All(props, p =>
        {
            Assert.Equal("odd/1", p.ItemId);
            Assert.True(p.Id > 0);
        });
    }

    [Fact]
    public async Task AddProperties_Empty_TrueNoChange()
    {
        Init();
        await AddItemsAsync(1);
        Assert.True(await _store.AddPropertiesAsync("odd/1", [], Cancel));
        Assert.Empty(await _store.GetPropertiesAsync("odd/1", Cancel));
    }

    [Fact]
    public async Task SetProperties_Replaced()
    {
        Init();
        await AddItemsAsync(1);
        await _store.AddPropertiesAsync("odd/1",
            [new BlobItemProperty { Name = "a", Value = "1" }], Cancel);

        Assert.True(await _store.SetPropertiesAsync("odd/1",
        [
            new BlobItemProperty { Name = "c", Value = "" },
            new BlobItemProperty { Name = "b", Value = "città" },
        ], Cancel));

        Assert.Equal(["b=città", "c="],
            (await _store.GetPropertiesAsync("odd/1", Cancel))
            .Select(p => $"{p.Name}={p.Value}"));
    }

    [Fact]
    public async Task SetProperties_EmptyList_Cleared()
    {
        Init();
        await AddItemsAsync(1);
        await _store.AddPropertiesAsync("odd/1",
            [new BlobItemProperty { Name = "a", Value = "1" }], Cancel);

        Assert.True(await _store.SetPropertiesAsync("odd/1", [], Cancel));
        Assert.Empty(await _store.GetPropertiesAsync("odd/1", Cancel));
    }

    [Fact]
    public async Task DeleteProperties_Ok()
    {
        Init();
        await AddItemsAsync(2);
        await _store.AddPropertiesAsync("odd/1",
            [new BlobItemProperty { Name = "a", Value = "1" }], Cancel);
        await _store.AddPropertiesAsync("even/2",
            [new BlobItemProperty { Name = "a", Value = "2" }], Cancel);

        await _store.DeletePropertiesAsync("odd/1", Cancel);

        Assert.Empty(await _store.GetPropertiesAsync("odd/1", Cancel));
        Assert.Single(await _store.GetPropertiesAsync("even/2", Cancel));
    }
    #endregion
}
