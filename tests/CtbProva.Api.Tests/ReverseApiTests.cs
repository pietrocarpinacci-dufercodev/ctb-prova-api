using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CtbProva.Api.Tests;

public class ReverseApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("ljuasdztv5w8", "8w5vtzdsaujl")]
    [InlineData("ab%20c", "c ba")]
    // "a" + "e" with combining acute + emoji (surrogate pair): reversed per text element.
    [InlineData("a%65%CC%81%F0%9F%98%80", "\U0001F600e\u0301a")]
    public async Task Reverse_returns_reversed_text(string path, string expected)
    {
        var response = await factory.CreateClient().GetAsync($"/api/reverse/{path}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(expected, await response.Content.ReadAsStringAsync());
    }
}
