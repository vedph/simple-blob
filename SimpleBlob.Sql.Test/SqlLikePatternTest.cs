using Xunit;

namespace SimpleBlob.Sql.Test;

public sealed class SqlLikePatternTest
{
    [Theory]
    [InlineData("abc", false)]
    [InlineData("a*c", true)]
    [InlineData("a?c", true)]
    [InlineData("a%c_", false)]
    [InlineData("", false)]
    public void HasWildcards_Ok(string pattern, bool expected)
    {
        Assert.Equal(expected, SqlLikePattern.HasWildcards(pattern));
    }

    [Theory]
    [InlineData("abc", "abc")]
    [InlineData("odd/*", "odd/%")]
    [InlineData("a?c", "a_c")]
    [InlineData("100%", @"100\%")]
    [InlineData("my_file*", @"my\_file%")]
    [InlineData(@"a\b", @"a\\b")]
    [InlineData("*_?%", @"%\__\%")]
    public void ToLike_Ok(string pattern, string expected)
    {
        Assert.Equal(expected, SqlLikePattern.ToLike(pattern));
    }
}
