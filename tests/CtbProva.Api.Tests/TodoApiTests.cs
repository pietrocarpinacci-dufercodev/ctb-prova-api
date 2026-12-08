using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CtbProva.Api.Tests;

public class TodoApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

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
        var todo = await created.Content.ReadFromJsonAsync<Todo>(Json);
        Assert.NotNull(todo);
        Assert.Equal("comprare il pane", todo.Title);
        Assert.False(todo.Done);

        var done = await client.PostAsync($"/api/todos/{todo.Id}/done", null);
        var completed = await done.Content.ReadFromJsonAsync<Todo>(Json);
        Assert.True(completed!.Done);

        var read = await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}", Json);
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

    [Theory]
    [InlineData("low", Priority.Low)]
    [InlineData("high", Priority.High)]
    [InlineData("Medium", Priority.Medium)]
    public async Task Created_todo_keeps_given_priority(string priority, Priority expected)
    {
        var created = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "pane", priority });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(expected, (await created.Content.ReadFromJsonAsync<Todo>(Json))!.Priority);
    }

    [Fact]
    public async Task Created_todo_defaults_to_medium_priority_serialized_as_string()
    {
        var created = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "pane" });

        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("medium", body.RootElement.GetProperty("priority").GetString());
    }

    [Theory]
    [InlineData("urgent")]
    [InlineData("1")]
    [InlineData("Low, High")]
    [InlineData("")]
    public async Task Invalid_priority_on_create_is_rejected_without_creating(string priority)
    {
        var client = factory.CreateClient();
        var title = $"invalid-{Guid.NewGuid()}";

        var response = await client.PostAsJsonAsync("/api/todos", new { title, priority });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("priority", out _));
        var all = await client.GetFromJsonAsync<List<Todo>>("/api/todos", Json);
        Assert.DoesNotContain(all!, t => t.Title == title);
    }

    // Non-string values fail JSON binding before the endpoint's own validation runs.
    [Theory]
    [InlineData("2")]
    [InlineData("true")]
    [InlineData("{}")]
    public async Task Non_string_priority_on_create_is_rejected_without_creating(string priorityJson)
    {
        var client = factory.CreateClient();
        var title = $"non-string-{Guid.NewGuid()}";
        var json = $"{{\"title\":\"{title}\",\"priority\":{priorityJson}}}";

        var response = await client.PostAsync("/api/todos", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var all = await client.GetFromJsonAsync<List<Todo>>("/api/todos", Json);
        Assert.DoesNotContain(all!, t => t.Title == title);
    }

    [Fact]
    public async Task Priority_can_be_changed_keeping_title_and_state()
    {
        var client = factory.CreateClient();
        var todo = await CreateAsync(client, "cambia", "low");
        await client.PostAsync($"/api/todos/{todo.Id}/done", null);

        var response = await client.PutAsJsonAsync($"/api/todos/{todo.Id}/priority", new { priority = "high" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<Todo>(Json);
        Assert.Equal(new Todo(todo.Id, "cambia", true, Priority.High), updated);
        Assert.Equal(updated, await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}", Json));
    }

    [Fact]
    public async Task Changing_priority_of_unknown_todo_returns_not_found()
    {
        var response = await factory.CreateClient().PutAsJsonAsync("/api/todos/9999/priority", new { priority = "high" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"priority\":null}")]
    [InlineData("{\"priority\":\"urgent\"}")]
    [InlineData("{\"priority\":\"2\"}")]
    public async Task Invalid_priority_change_is_rejected_without_changes(string json)
    {
        var client = factory.CreateClient();
        var todo = await CreateAsync(client, "fermo", "low");

        var response = await client.PutAsync($"/api/todos/{todo.Id}/priority", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(todo, await client.GetFromJsonAsync<Todo>($"/api/todos/{todo.Id}", Json));
    }

    [Fact]
    public async Task List_can_be_filtered_by_priority_ordered_by_id()
    {
        var client = factory.CreateClient();
        var first = await CreateAsync(client, "a", "high");
        await CreateAsync(client, "b", "low");
        var third = await CreateAsync(client, "c", "high");

        var filtered = await client.GetFromJsonAsync<List<Todo>>("/api/todos?priority=high", Json);

        Assert.All(filtered!, t => Assert.Equal(Priority.High, t.Priority));
        Assert.Contains(first, filtered!);
        Assert.Contains(third, filtered!);
        Assert.Equal(filtered!.OrderBy(t => t.Id).Select(t => t.Id), filtered!.Select(t => t.Id));
    }

    [Fact]
    public async Task Unfiltered_list_contains_all_priorities_ordered_by_id()
    {
        var client = factory.CreateClient();
        await CreateAsync(client, "x", "high");
        await CreateAsync(client, "y", "low");

        var all = await client.GetFromJsonAsync<List<Todo>>("/api/todos", Json);

        Assert.Contains(all!, t => t.Priority == Priority.High);
        Assert.Contains(all!, t => t.Priority == Priority.Low);
        Assert.Equal(all!.OrderBy(t => t.Id).Select(t => t.Id), all!.Select(t => t.Id));
    }

    [Theory]
    [InlineData("urgent")]
    [InlineData("0")]
    public async Task Invalid_priority_filter_is_rejected(string priority)
    {
        var response = await factory.CreateClient().GetAsync($"/api/todos?priority={priority}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<Todo> CreateAsync(HttpClient client, string title, string priority)
    {
        var response = await client.PostAsJsonAsync("/api/todos", new { title, priority });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Todo>(Json))!;
    }
}
