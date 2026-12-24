namespace Lintumi.Updates.Tests;

public sealed class UpdateFeedTests
{
    [Theory]
    [InlineData("http://127.0.0.1:8123", "http://127.0.0.1:8123")]
    [InlineData("http://127.0.0.1:8123/feed/", "http://127.0.0.1:8123/feed")]
    [InlineData("http://localhost:8123/", "http://localhost:8123")]
    [InlineData("http://[::1]:8123/", "http://[::1]:8123")]
    public void Accepts_a_server_on_this_machine(string value, string expected)
    {
        Assert.True(UpdateFeed.TryParseRehearsal(value, out var url));
        Assert.Equal(expected, url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("feed")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("http://192.0.2.1/")]
    [InlineData("http://127.0.0.1.example.com/")]
    [InlineData("http://127.0.0.1@example.com/")]
    [InlineData("http://user@127.0.0.1/")]
    [InlineData("http://127.0.0.1/?a=b")]
    [InlineData("file:///C:/feed")]
    public void Refuses_everything_else(string? value)
    {
        Assert.False(UpdateFeed.TryParseRehearsal(value, out var url));
        Assert.Null(url);
    }
}
