using System;
using System.Text;

namespace SimpleBlob.Sql;

/// <summary>
/// Helper for building SQL <c>LIKE</c> patterns from user patterns using
/// the wildcards <c>*</c> (any character 0-N times) and <c>?</c> (any single
/// character). All the other characters are matched literally, including
/// the <c>LIKE</c> special characters <c>%</c> and <c>_</c>, which are
/// escaped with backslash (the default escape character in PostgreSQL
/// and standard SQL with <c>ESCAPE '\'</c>).
/// </summary>
public static class SqlLikePattern
{
    /// <summary>
    /// Determines whether the specified pattern has any wildcards.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <returns>True if wildcards are found.</returns>
    /// <exception cref="ArgumentNullException">pattern</exception>
    public static bool HasWildcards(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return pattern.AsSpan().IndexOfAny('*', '?') > -1;
    }

    /// <summary>
    /// Converts the specified user pattern into a <c>LIKE</c> pattern.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <returns>LIKE pattern.</returns>
    /// <exception cref="ArgumentNullException">pattern</exception>
    public static string ToLike(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        StringBuilder sb = new(pattern.Length + 4);
        foreach (char c in pattern)
        {
            switch (c)
            {
                case '*':
                    sb.Append('%');
                    break;
                case '?':
                    sb.Append('_');
                    break;
                case '%':
                case '_':
                case '\\':
                    sb.Append('\\').Append(c);
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }
}
