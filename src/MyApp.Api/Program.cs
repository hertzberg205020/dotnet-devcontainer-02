using Microsoft.EntityFrameworkCore;
using MyApp.Domain;
using MyApp.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Connection string 'Default' is not configured (expected via ConnectionStrings__Default env var)."
            )
    )
);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapGet(
    "/health/db",
    async (AppDbContext db) =>
        await db.Database.CanConnectAsync() ? Results.Ok("db: connected") : Results.StatusCode(503)
);

var todos = app.MapGroup("/api/todos");

todos.MapGet("/", async (AppDbContext db) => await db.Todos.AsNoTracking().ToListAsync());

todos.MapGet(
    "/{id:int}",
    async (int id, AppDbContext db) =>
        await db.Todos.FindAsync(id) is { } todo ? Results.Ok(todo) : Results.NotFound()
);

todos.MapPost(
    "/",
    async (CreateTodoRequest request, AppDbContext db) =>
    {
        var todo = new Todo
        {
            Title = request.Title,
            IsCompleted = false,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Todos.Add(todo);
        await db.SaveChangesAsync();
        return Results.Created($"/api/todos/{todo.Id}", todo);
    }
);

todos.MapPut(
    "/{id:int}",
    async (int id, UpdateTodoRequest request, AppDbContext db) =>
    {
        var todo = await db.Todos.FindAsync(id);
        if (todo is null)
            return Results.NotFound();

        todo.Title = request.Title;
        todo.IsCompleted = request.IsCompleted;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
);

todos.MapDelete(
    "/{id:int}",
    async (int id, AppDbContext db) =>
    {
        var todo = await db.Todos.FindAsync(id);
        if (todo is null)
            return Results.NotFound();

        db.Todos.Remove(todo);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
);

var summaries = new[]
{
    "Freezing",
    "Bracing",
    "Chilly",
    "Cool",
    "Mild",
    "Warm",
    "Balmy",
    "Hot",
    "Sweltering",
    "Scorching",
};

app.MapGet(
        "/weatherforecast",
        () =>
        {
            var forecast = Enumerable
                .Range(1, 5)
                .Select(index => new WeatherForecast(
                    DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                    Random.Shared.Next(-20, 55),
                    summaries[Random.Shared.Next(summaries.Length)]
                ))
                .ToArray();
            return forecast;
        }
    )
    .WithName("GetWeatherForecast")
    .WithOpenApi();

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

record CreateTodoRequest(string Title);

record UpdateTodoRequest(string Title, bool IsCompleted);

public partial class Program { }
