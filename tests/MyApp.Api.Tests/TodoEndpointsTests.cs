using System.Net;
using System.Net.Http.Json;
using MyApp.Domain;

namespace MyApp.Api.Tests;

public class TodoEndpointsTests(TodoApiFactory factory) : IClassFixture<TodoApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Create_returns_201_with_location_and_persisted_todo()
    {
        var response = await _client.PostAsJsonAsync("/api/todos", new { Title = "buy milk" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<Todo>();
        Assert.NotNull(created);
        Assert.True(created!.Id > 0);
        Assert.Equal("buy milk", created.Title);
        Assert.False(created.IsCompleted);
        Assert.Equal($"/api/todos/{created.Id}", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task GetById_returns_created_todo()
    {
        var created = await CreateTodoAsync("walk the dog");

        var todo = await _client.GetFromJsonAsync<Todo>($"/api/todos/{created.Id}");

        Assert.NotNull(todo);
        Assert.Equal(created.Id, todo!.Id);
        Assert.Equal("walk the dog", todo.Title);
    }

    [Fact]
    public async Task List_contains_created_todo()
    {
        var created = await CreateTodoAsync("read a book");

        var todos = await _client.GetFromJsonAsync<List<Todo>>("/api/todos");

        Assert.NotNull(todos);
        Assert.Contains(todos!, t => t.Id == created.Id && t.Title == "read a book");
    }

    [Fact]
    public async Task Update_changes_fields_and_returns_204()
    {
        var created = await CreateTodoAsync("draft email");

        var update = await _client.PutAsJsonAsync(
            $"/api/todos/{created.Id}",
            new { Title = "send email", IsCompleted = true }
        );
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        var updated = await _client.GetFromJsonAsync<Todo>($"/api/todos/{created.Id}");
        Assert.NotNull(updated);
        Assert.Equal("send email", updated!.Title);
        Assert.True(updated.IsCompleted);
    }

    [Fact]
    public async Task Delete_removes_todo_and_returns_204_then_404()
    {
        var created = await CreateTodoAsync("temporary");

        var delete = await _client.DeleteAsync($"/api/todos/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var get = await _client.GetAsync($"/api/todos/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task GetById_unknown_returns_404()
    {
        var get = await _client.GetAsync("/api/todos/999999");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Update_unknown_returns_404()
    {
        var update = await _client.PutAsJsonAsync(
            "/api/todos/999999",
            new { Title = "nope", IsCompleted = false }
        );
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
    }

    private async Task<Todo> CreateTodoAsync(string title)
    {
        var response = await _client.PostAsJsonAsync("/api/todos", new { Title = title });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Todo>())!;
    }
}
