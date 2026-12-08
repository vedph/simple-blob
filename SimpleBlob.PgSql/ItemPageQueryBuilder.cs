using Npgsql;
using NpgsqlTypes;
using SimpleBlob.Core;
using SimpleBlob.Sql;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SimpleBlob.PgSql;

/// <summary>
/// Query builder for items browsers.
/// </summary>
public static class ItemPageQueryBuilder
{
    private static DateTime ToUtc(DateTime dt) => dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };

    private static string BuildPropertiesClause(
        IList<BlobItemPropertyFilter> properties, NpgsqlCommand cmd)
    {
        // EXISTS(SELECT 1 FROM item_property AS ip WHERE ip.item_id=i.id
        // AND ((ip.name=@p1n AND ip.value LIKE @p1v) OR ...))
        StringBuilder sb = new();
        sb.Append("EXISTS(SELECT 1 FROM ").Append(SqlSimpleBlobStore.T_PROP)
          .Append(" AS ip WHERE ip.item_id=i.id AND (");

        for (int i = 0; i < properties.Count; i++)
        {
            if (i > 0) sb.Append(" OR ");

            BlobItemPropertyFilter p = properties[i];
            string pn = $"p{i + 1}n";
            cmd.Parameters.AddWithValue(pn, NpgsqlDbType.Varchar, p.Name);
            sb.Append("(ip.name=@").Append(pn);

            string value = p.Value ?? "*";
            if (value != "*")
            {
                string pv = $"p{i + 1}v";
                if (SqlLikePattern.HasWildcards(value))
                {
                    cmd.Parameters.AddWithValue(pv, NpgsqlDbType.Varchar,
                        SqlLikePattern.ToLike(value));
                    sb.Append(" AND ip.value LIKE @").Append(pv);
                }
                else
                {
                    cmd.Parameters.AddWithValue(pv, NpgsqlDbType.Varchar, value);
                    sb.Append(" AND ip.value=@").Append(pv);
                }
            }
            sb.Append(')');
        }
        sb.Append("))");
        return sb.ToString();
    }

    /// <summary>
    /// Builds the queries for the specified filter, adding the required
    /// parameters to <paramref name="cmd"/>. Both the returned queries
    /// use the same parameters.
    /// </summary>
    /// <param name="filter">The filter.</param>
    /// <param name="cmd">The target command.</param>
    /// <returns>Queries.</returns>
    /// <exception cref="ArgumentNullException">filter or cmd</exception>
    /// <exception cref="ArgumentOutOfRangeException">Invalid page number
    /// or size.</exception>
    public static ItemPageQuery Build(BlobItemFilter filter, NpgsqlCommand cmd)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(cmd);
        ArgumentOutOfRangeException.ThrowIfLessThan(filter.PageNumber, 1,
            nameof(filter));
        ArgumentOutOfRangeException.ThrowIfLessThan(filter.PageSize, 1,
            nameof(filter));

        List<string> clauses = [];

        // content is required for MIME type and size filters (inner join);
        // the user filter matches either the item or its content, which
        // may be missing (left join)
        bool contentRequired = !string.IsNullOrEmpty(filter.MimeType)
            || filter.MinSize > 0 || filter.MaxSize > 0;
        bool hasUser = !string.IsNullOrEmpty(filter.UserId);

        // ID
        if (!string.IsNullOrEmpty(filter.Id))
        {
            if (SqlLikePattern.HasWildcards(filter.Id))
            {
                cmd.Parameters.AddWithValue("id", NpgsqlDbType.Varchar,
                    SqlLikePattern.ToLike(filter.Id));
                clauses.Add("i.id LIKE @id");
            }
            else
            {
                cmd.Parameters.AddWithValue("id", NpgsqlDbType.Varchar,
                    filter.Id);
                clauses.Add("i.id=@id");
            }
        }

        // MIME type
        if (!string.IsNullOrEmpty(filter.MimeType))
        {
            cmd.Parameters.AddWithValue("mime_type", NpgsqlDbType.Varchar,
                filter.MimeType);
            clauses.Add("ic.mime_type=@mime_type");
        }

        // min date
        if (filter.MinDateModified.HasValue)
        {
            cmd.Parameters.AddWithValue("min_date", NpgsqlDbType.TimestampTz,
                ToUtc(filter.MinDateModified.Value));
            clauses.Add("i.date_modified>=@min_date");
        }

        // max date
        if (filter.MaxDateModified.HasValue)
        {
            cmd.Parameters.AddWithValue("max_date", NpgsqlDbType.TimestampTz,
                ToUtc(filter.MaxDateModified.Value));
            clauses.Add("i.date_modified<=@max_date");
        }

        // min size
        if (filter.MinSize > 0)
        {
            cmd.Parameters.AddWithValue("min_size", NpgsqlDbType.Bigint,
                filter.MinSize);
            clauses.Add("ic.size>=@min_size");
        }

        // max size
        if (filter.MaxSize > 0)
        {
            cmd.Parameters.AddWithValue("max_size", NpgsqlDbType.Bigint,
                filter.MaxSize);
            clauses.Add("ic.size<=@max_size");
        }

        // user ID
        if (hasUser)
        {
            cmd.Parameters.AddWithValue("user_id", NpgsqlDbType.Varchar,
                filter.UserId!);
            clauses.Add("(i.user_id=@user_id OR ic.user_id=@user_id)");
        }

        // properties
        if (filter.Properties?.Count > 0)
            clauses.Add(BuildPropertiesClause(filter.Properties, cmd));

        // FROM ... WHERE ...
        StringBuilder from = new();
        from.Append(SqlSimpleBlobStore.T_ITEM).Append(" AS i");
        if (contentRequired)
        {
            from.Append(" INNER JOIN ").Append(SqlSimpleBlobStore.T_CONT)
                .Append(" AS ic ON i.id=ic.item_id");
        }
        else if (hasUser)
        {
            from.Append(" LEFT JOIN ").Append(SqlSimpleBlobStore.T_CONT)
                .Append(" AS ic ON i.id=ic.item_id");
        }
        if (clauses.Count > 0)
            from.Append("\nWHERE ").Append(string.Join("\nAND ", clauses));

        string data = "SELECT i.id,i.user_id,i.date_modified FROM " + from +
            "\nORDER BY i.id OFFSET " +
            filter.GetSkipCount().ToString(CultureInfo.InvariantCulture) +
            " LIMIT " +
            filter.PageSize.ToString(CultureInfo.InvariantCulture) + ";";
        string count = "SELECT COUNT(i.id) FROM " + from + ";";

        return new ItemPageQuery(data, count);
    }
}

/// <summary>
/// The queries built by <see cref="ItemPageQueryBuilder"/>.
/// </summary>
/// <param name="Data">The query returning the page's items.</param>
/// <param name="Count">The query returning the total count of matching
/// items.</param>
public sealed record ItemPageQuery(string Data, string Count);
