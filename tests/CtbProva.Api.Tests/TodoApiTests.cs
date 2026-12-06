using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CtbProva.Api.Tests;

public record TodoDto(int Id, string Title, bool Done, string Priority);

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
        var todo = await created.Content.ReadFromJsonAsync<TodoDto>();
        Assert.NotNull(todo);
        Assert.Equal("comprare il pane", todo.Title);
        Assert.False(todo.Done);

        var done = await client.PostAsync($"/api/todos/{todo.Id}/done", null);
        var completed = await done.Content.ReadFromJsonAsync<TodoDto>();
        Assert.True(completed!.Done);

        var read = await client.GetFromJsonAsync<TodoDto>($"/api/todos/{todo.Id}");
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
    public async Task Created_todo_defaults_to_medium_priority()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "senza priorità" });

        var todo = await response.Content.ReadFromJsonAsync<TodoDto>();
        Assert.Equal("medium", todo!.Priority);
    }

    [Fact]
    public async Task Created_todo_keeps_given_priority()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "urgente", priority = "High" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains("\"priority\":\"high\"", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("urgent")]
    [InlineData("1")]
    public async Task Invalid_priority_on_create_is_rejected(string priority)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "x", priority });

        await AssertPriorityProblem(response);
    }

    [Fact]
    public async Task Invalid_priority_on_create_does_not_add_todo()
    {
        var client = factory.CreateClient();
        var title = $"non valida {Guid.NewGuid()}";

        var response = await client.PostAsJsonAsync("/api/todos", new { title, priority = "urgent" });

        await AssertPriorityProblem(response);
        var list = await client.GetFromJsonAsync<List<TodoDto>>("/api/todos");
        Assert.DoesNotContain(list!, t => t.Title == title);
    }

    [Fact]
    public async Task Numeric_priority_on_create_is_rejected()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/todos", new { title = "x", priority = 1 });

        // A JSON number fails binding to string? before the handler: generic 400, not a ValidationProblem.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Priority_can_be_changed()
    {
        var client = factory.CreateClient();
        var todo = await Create(client, "cambia priorità", "low");

        var response = await client.PutAsJsonAsync($"/api/todos/{todo.Id}/priority", new { priority = "high" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TodoDto>();
        Assert.Equal(todo with { Priority = "high" }, updated);
    }

    [Theory]
    [InlineData("{\"priority\":\"urgent\"}")]
    [InlineData("{}")]
    public async Task Invalid_priority_on_change_is_rejected(string body)
    {
        var client = factory.CreateClient();
        var todo = await Create(client, "resta bassa", "low");

        var response = await client.PutAsync($"/api/todos/{todo.Id}/priority",
            new StringContent(body, Encoding.UTF8, "application/json"));

        await AssertPriorityProblem(response);
        var read = await client.GetFromJsonAsync<TodoDto>($"/api/todos/{todo.Id}");
        Assert.Equal("low", read!.Priority);
    }

    [Fact]
    public async Task Priority_change_on_unknown_todo_returns_not_found()
    {
        var response = await factory.CreateClient().PutAsJsonAsync("/api/todos/9999/priority", new { priority = "high" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Todos_can_be_filtered_by_priority()
    {
        var client = factory.CreateClient();
        var high = await Create(client, "filtro alta", "high");
        await Create(client, "filtro bassa", "low");

        var list = await client.GetFromJsonAsync<List<TodoDto>>("/api/todos?priority=high");

        Assert.Contains(high, list!);
        Assert.All(list!, t => Assert.Equal("high", t.Priority));
    }

    [Fact]
    public async Task Invalid_priority_filter_is_rejected()
    {
        var response = await factory.CreateClient().GetAsync("/api/todos?priority=urgent");

        await AssertPriorityProblem(response);
    }

    private static async Task<TodoDto> Create(HttpClient client, string title, string priority)
    {
        var response = await client.PostAsJsonAsync("/api/todos", new { title, priority });
        return (await response.Content.ReadFromJsonAsync<TodoDto>())!;
    }

    private static async Task AssertPriorityProblem(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problem!.Errors.ContainsKey("priority"));
    }
}
