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
    public async Task Created_todo_keeps_given_priority()
    {
        var created = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "urgente", priority = "alta" });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("alta", (await created.Content.ReadFromJsonAsync<Todo>())!.Priority);
    }

    [Fact]
    public async Task Created_todo_without_priority_defaults_to_media()
    {
        var created = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "normale" });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("media", (await created.Content.ReadFromJsonAsync<Todo>())!.Priority);
    }

    [Theory]
    [InlineData("urgente")]
    [InlineData("Alta")]
    [InlineData("")]
    public async Task Invalid_priority_on_create_is_rejected(string priority)
    {
        var client = factory.CreateClient();
        var title = $"invalida '{priority}'";

        var response = await client.PostAsJsonAsync("/api/todos", new { title, priority });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Equal(["priority"], problem!.Errors.Keys);
        var todos = await client.GetFromJsonAsync<List<Todo>>("/api/todos");
        Assert.DoesNotContain(todos!, t => t.Title == title);
    }

    [Fact]
    public async Task Priority_can_be_updated()
    {
        var client = factory.CreateClient();
        var todo = await CreateAsync(client, "da cambiare", "media");

        var response = await client.PutAsJsonAsync($"/api/todos/{todo.Id}/priority", new { priority = "bassa" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("bassa", (await response.Content.ReadFromJsonAsync<Todo>())!.Priority);
        Assert.Equal("bassa", (await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}"))!.Priority);
    }

    [Fact]
    public async Task Priority_update_on_unknown_todo_returns_not_found()
    {
        var response = await factory.CreateClient().PutAsJsonAsync("/api/todos/9999/priority", new { priority = "alta" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("""{ "priority": "urgente" }""")]
    [InlineData("""{ "priority": null }""")]
    [InlineData("{}")]
    public async Task Invalid_priority_update_is_rejected_and_todo_unchanged(string body)
    {
        var client = factory.CreateClient();
        var todo = await CreateAsync(client, "fisso", "alta");

        var response = await client.PutAsync(
            $"/api/todos/{todo.Id}/priority",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("alta", (await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}"))!.Priority);
    }

    [Fact]
    public async Task Todos_can_be_filtered_by_priority()
    {
        var client = factory.CreateClient();
        var low = await CreateAsync(client, "filtro bassa", "bassa");
        var high = await CreateAsync(client, "filtro alta", "alta");

        var filtered = await client.GetFromJsonAsync<List<Todo>>("/api/todos?priority=bassa");

        // The factory is shared across tests, so other todos may be present.
        Assert.All(filtered!, t => Assert.Equal("bassa", t.Priority));
        Assert.Contains(filtered!, t => t.Id == low.Id);
        Assert.DoesNotContain(filtered!, t => t.Id == high.Id);
    }

    [Fact]
    public async Task Unfiltered_list_returns_all_todos_ordered_by_id()
    {
        var client = factory.CreateClient();
        var low = await CreateAsync(client, "tutti bassa", "bassa");
        var high = await CreateAsync(client, "tutti alta", "alta");

        var all = await client.GetFromJsonAsync<List<Todo>>("/api/todos");

        Assert.Contains(all!, t => t.Id == low.Id);
        Assert.Contains(all!, t => t.Id == high.Id);
        Assert.Equal(all!.Select(t => t.Id).Order(), all!.Select(t => t.Id));
    }

    [Fact]
    public async Task Invalid_priority_filter_is_rejected()
    {
        var response = await factory.CreateClient().GetAsync("/api/todos?priority=urgente");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<Todo> CreateAsync(HttpClient client, string title, string priority)
    {
        var response = await client.PostAsJsonAsync("/api/todos", new { title, priority });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Todo>())!;
    }
}
