using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CtbProva.Api.Tests;

public class ReverseApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Reverse_returns_reversed_plain_text()
    {
        var response = await factory.CreateClient().GetAsync("/api/reverse/bi6h3ete5vb6");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("6bv5ete3h6ib", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reverse_keeps_surrogate_pairs_intact()
    {
        var response = await factory.CreateClient().GetAsync("/api/reverse/" + Uri.EscapeDataString("ab😀"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("😀ba", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reverse_decodes_url_encoded_text()
    {
        var body = await factory.CreateClient().GetStringAsync("/api/reverse/ciao%20mondo");

        Assert.Equal("odnom oaic", body);
    }
}
