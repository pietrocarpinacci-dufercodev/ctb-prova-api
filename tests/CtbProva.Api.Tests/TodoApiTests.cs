using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CtbProva.Api.Tests;

public class TodoApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_returns_ok()
    {
        var response = await factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Created_todo_can_be_read_and_completed()
    {
        var client = factory.CreateClient();

        var created = await client.PostAsJsonAsync("/api/todos", new { title = "  comprare il pane  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var todo = await created.Content.ReadFromJsonAsync<Todo>();
        Assert.NotNull(todo);
        Assert.Equal("comprare il pane", todo.Title);
        Assert.False(todo.Done);

        var done = await client.PostAsync($"/api/todos/{todo.Id}/done", null);
        var completed = await done.Content.ReadFromJsonAsync<Todo>();
        Assert.True(completed!.Done);

        var read = await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}");
        Assert.True(read!.Done);
    }

    [Fact]
    public async Task Empty_title_is_rejected()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = " " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_todo_returns_not_found()
    {
        var response = await factory.CreateClient().GetAsync("/api/todos/9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Todo_is_created_with_given_priority()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "urgente", priority = "high" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var todo = await response.Content.ReadFromJsonAsync<Todo>();
        Assert.Equal("high", todo!.Priority);
    }

    [Fact]
    public async Task Todo_without_priority_defaults_to_medium()
    {
        var client = factory.CreateClient();

        var missing = await (await client.PostAsJsonAsync("/api/todos", new { title = "senza" })).Content.ReadFromJsonAsync<Todo>();
        var nullPriority = await (await client.PostAsJsonAsync("/api/todos", new { title = "nulla", priority = (string?)null })).Content.ReadFromJsonAsync<Todo>();

        Assert.Equal("medium", missing!.Priority);
        Assert.Equal("medium", nullPriority!.Priority);
    }

    [Theory]
    [InlineData("urgent")]
    [InlineData("HIGH")]
    [InlineData("2")]
    [InlineData("")]
    public async Task Unknown_priority_is_rejected_on_create(string priority)
    {
        var client = factory.CreateClient();
        var title = $"rifiutato {priority}";

        var response = await client.PostAsJsonAsync("/api/todos", new { title, priority });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Contains("priority", problem!.Errors.Keys);
        Assert.DoesNotContain((await client.GetFromJsonAsync<List<Todo>>("/api/todos"))!, t => t.Title == title);
    }

    [Fact]
    public async Task Priority_can_be_changed()
    {
        var client = factory.CreateClient();
        var todo = await (await client.PostAsJsonAsync("/api/todos", new { title = "da cambiare" })).Content.ReadFromJsonAsync<Todo>();

        var response = await client.PutAsJsonAsync($"/api/todos/{todo!.Id}/priority", new { priority = "low" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("low", (await response.Content.ReadFromJsonAsync<Todo>())!.Priority);
        Assert.Equal("low", (await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}"))!.Priority);
    }

    [Theory]
    [InlineData("{\"priority\":\"urgent\"}")]
    [InlineData("{\"priority\":null}")]
    [InlineData("{}")]
    public async Task Invalid_priority_change_is_rejected(string body)
    {
        var client = factory.CreateClient();
        var todo = await (await client.PostAsJsonAsync("/api/todos", new { title = "fisso", priority = "high" })).Content.ReadFromJsonAsync<Todo>();

        var response = await client.PutAsync($"/api/todos/{todo!.Id}/priority", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Contains("priority", problem!.Errors.Keys);
        Assert.Equal("high", (await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}"))!.Priority);
    }

    [Fact]
    public async Task Priority_change_on_unknown_todo_returns_not_found()
    {
        var response = await factory.CreateClient().PutAsJsonAsync("/api/todos/9999/priority", new { priority = "low" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Todos_can_be_filtered_by_priority()
    {
        var client = factory.CreateClient();
        var high = await (await client.PostAsJsonAsync("/api/todos", new { title = "alta", priority = "high" })).Content.ReadFromJsonAsync<Todo>();
        var low = await (await client.PostAsJsonAsync("/api/todos", new { title = "bassa", priority = "low" })).Content.ReadFromJsonAsync<Todo>();

        var filtered = await client.GetFromJsonAsync<List<Todo>>("/api/todos?priority=high");
        var all = await client.GetFromJsonAsync<List<Todo>>("/api/todos");

        // The factory is shared across tests: other todos may exist, so check membership, not equality.
        Assert.All(filtered!, t => Assert.Equal("high", t.Priority));
        Assert.Contains(filtered!, t => t.Id == high!.Id);
        Assert.Contains(all!, t => t.Id == high!.Id);
        Assert.Contains(all!, t => t.Id == low!.Id);
        Assert.Equal(all!.Select(t => t.Id).Order(), all!.Select(t => t.Id));
    }

    [Fact]
    public async Task Unknown_priority_filter_is_rejected()
    {
        var response = await factory.CreateClient().GetAsync("/api/todos?priority=urgent");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
