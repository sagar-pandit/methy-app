using Methi.Gateway.Auth;

namespace Methi.Gateway.Tests;

public class ReturnUrlTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/profile")]
    [InlineData("/restaurants?page=2")]
    [InlineData("/restaurants/10000000-0000-0000-0000-000000000001")]
    [InlineData("/restaurants?q=%2F%2Fevil.example")]
    public void Paths_inside_the_app_are_kept(string url) => Assert.Equal(url, ReturnUrl.InApp(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("profile")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("///evil.example")]
    [InlineData("\\\\evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("%2F%2Fevil.example")]
    [InlineData("https%3A%2F%2Fevil.example")]
    [InlineData("/\t/evil.example")]
    [InlineData("/\r\nSet-Cookie:x=1")]
    [InlineData("/caf\u00e9")]
    [InlineData("/ profile")]
    public void Anything_else_becomes_the_start_page(string? url) => Assert.Equal("/", ReturnUrl.InApp(url));

    [Fact]
    public void Two_thousand_characters_is_the_longest_that_is_kept()
    {
        var longest = "/" + new string('a', 1999);

        Assert.Equal(longest, ReturnUrl.InApp(longest));
        Assert.Equal("/", ReturnUrl.InApp(longest + "a"));
    }
}
