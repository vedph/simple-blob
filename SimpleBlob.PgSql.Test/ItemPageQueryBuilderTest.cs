using Npgsql;
using NpgsqlTypes;
using SimpleBlob.Core;
using System;
using Xunit;

namespace SimpleBlob.PgSql.Test;

public sealed class ItemPageQueryBuilderTest
{
    private static (ItemPageQuery Query, NpgsqlCommand Cmd) Build(
        BlobItemFilter filter)
    {
        NpgsqlCommand cmd = new();
        return (ItemPageQueryBuilder.Build(filter, cmd), cmd);
    }

    [Fact]
    public void Build_NoFilter_NoWhere()
    {
        var (query, cmd) = Build(new BlobItemFilter
        {
            PageNumber = 3,
            PageSize = 10
        });

        Assert.Equal("SELECT i.id,i.user_id,i.date_modified FROM item AS i\n" +
            "ORDER BY i.id OFFSET 20 LIMIT 10;", query.Data);
        Assert.Equal("SELECT COUNT(i.id) FROM item AS i;", query.Count);
        Assert.Empty(cmd.Parameters);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    public void Build_InvalidPaging_Throws(int number, int size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(
            new BlobItemFilter { PageNumber = number, PageSize = size }));
    }

    [Fact]
    public void Build_PlainId_Equality()
    {
        var (query, cmd) = Build(new BlobItemFilter { Id = "my_file" });

        Assert.Contains("\nWHERE i.id=@id", query.Count);
        Assert.Equal("my_file", cmd.Parameters["id"].Value);
    }

    [Fact]
    public void Build_WildcardId_EscapedLike()
    {
        var (query, cmd) = Build(new BlobItemFilter { Id = "my_file*" });

        Assert.Contains("i.id LIKE @id", query.Count);
        Assert.Equal(@"my\_file%", cmd.Parameters["id"].Value);
    }

    [Fact]
    public void Build_UserOnly_LeftJoin()
    {
        var (query, cmd) = Build(new BlobItemFilter { UserId = "zeus" });

        Assert.Equal("SELECT COUNT(i.id) FROM item AS i " +
            "LEFT JOIN item_content AS ic ON i.id=ic.item_id\n" +
            "WHERE (i.user_id=@user_id OR ic.user_id=@user_id);",
            query.Count);
        Assert.Equal("zeus", cmd.Parameters["user_id"].Value);
    }

    [Fact]
    public void Build_MimeAndUser_InnerJoinAndClauses()
    {
        var (query, _) = Build(new BlobItemFilter
        {
            Id = "a",
            MimeType = "text/plain",
            UserId = "zeus"
        });

        Assert.Equal("SELECT COUNT(i.id) FROM item AS i " +
            "INNER JOIN item_content AS ic ON i.id=ic.item_id\n" +
            "WHERE i.id=@id\n" +
            "AND ic.mime_type=@mime_type\n" +
            "AND (i.user_id=@user_id OR ic.user_id=@user_id);",
            query.Count);
    }

    [Fact]
    public void Build_DatesAndSizes_TypedParameters()
    {
        var (query, cmd) = Build(new BlobItemFilter
        {
            MinDateModified = new DateTime(2020, 1, 1, 0, 0, 0,
                DateTimeKind.Unspecified),
            MaxDateModified = new DateTime(2021, 1, 1, 0, 0, 0,
                DateTimeKind.Utc),
            MinSize = 1,
            MaxSize = 100
        });

        Assert.Contains("INNER JOIN item_content", query.Count);
        Assert.Contains("i.date_modified>=@min_date", query.Count);
        Assert.Contains("i.date_modified<=@max_date", query.Count);
        Assert.Contains("ic.size>=@min_size", query.Count);
        Assert.Contains("ic.size<=@max_size", query.Count);

        NpgsqlParameter min = cmd.Parameters["min_date"];
        Assert.Equal(NpgsqlDbType.TimestampTz, min.NpgsqlDbType);
        Assert.Equal(DateTimeKind.Utc, ((DateTime)min.Value!).Kind);
        Assert.Equal(NpgsqlDbType.Bigint, cmd.Parameters["max_size"].NpgsqlDbType);
    }

    [Fact]
    public void Build_Properties_ExistsClause()
    {
        var (query, cmd) = Build(new BlobItemFilter
        {
            Properties =
            [
                new BlobItemPropertyFilter("author", "V*"),
                new BlobItemPropertyFilter("lang", "*"),
                new BlobItemPropertyFilter("date", "1990"),
            ]
        });

        Assert.Equal("SELECT COUNT(i.id) FROM item AS i\n" +
            "WHERE EXISTS(SELECT 1 FROM item_property AS ip " +
            "WHERE ip.item_id=i.id AND (" +
            "(ip.name=@p1n AND ip.value LIKE @p1v) OR " +
            "(ip.name=@p2n) OR " +
            "(ip.name=@p3n AND ip.value=@p3v)));",
            query.Count);
        Assert.Equal("V%", cmd.Parameters["p1v"].Value);
        Assert.False(cmd.Parameters.Contains("p2v"));
        Assert.Equal("1990", cmd.Parameters["p3v"].Value);
    }
}
