using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CtbProva.Api.Tests;

public class ReverseApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Reverse_returns_reversed_plain_text()
    {
        var response = await factory.CreateClient().GetAsync("/api/reverse/tbfs6mimsam7");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("7masmim6sfbt", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("ab\U0001F600", "\U0001F600ba")] // surrogate pair stays intact
    [InlineData("e\u0301x", "xe\u0301")] // combining accent stays on its letter
    public async Task Reverse_keeps_graphemes_intact(string text, string expected)
    {
        var response = await factory.CreateClient().GetAsync($"/api/reverse/{Uri.EscapeDataString(text)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reverse_without_text_returns_not_found()
    {
        var response = await factory.CreateClient().GetAsync("/api/reverse/");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
