using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDb>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
var redis = builder.Configuration.GetConnectionString("Redis");
if (string.IsNullOrEmpty(redis))
    builder.Services.AddDistributedMemoryCache();
else
    builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redis);
builder.Services.AddHealthChecks();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<AppDb>().Database.EnsureCreated();

app.MapHealthChecks("/health");

const string CacheKey = "tasks:all";

app.MapGet("/tasks", async (AppDb db, IDistributedCache cache) =>
{
    var cached = await cache.GetStringAsync(CacheKey);
    if (cached is not null)
        return Results.Content(cached, "application/json");

    var tasks = await db.Tasks.AsNoTracking().ToListAsync();
    var json = JsonSerializer.Serialize(tasks, JsonSerializerOptions.Web);
    await cache.SetStringAsync(CacheKey, json, new DistributedCacheEntryOptions
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30)
    });
    return Results.Content(json, "application/json");
});

app.MapPost("/tasks", async (AppDb db, IDistributedCache cache, CreateTask input) =>
{
    if (string.IsNullOrWhiteSpace(input.Title))
        return Results.BadRequest("Título obrigatório");

    var task = new TaskItem { Title = input.Title};
    db.Tasks.Add(task);
    await db.SaveChangesAsync();
    await cache.RemoveAsync(CacheKey);
    return Results.Created($"/tasks/{task.Id}", task);
});

app.MapPatch("/tasks/{id:int}/done", async (int id, AppDb db, IDistributedCache cache) =>
{
    var task = await db.Tasks.FindAsync(id);
    if (task is null) return Results.NotFound();
    task.Done = true;
    await db.SaveChangesAsync();
    await cache.RemoveAsync(CacheKey);
    return Results.Ok(task);
});

app.Run();

public record CreateTask(string Title);

public class TaskItem
{
    public int Id {get; set;}
    public required string Title {get; set;}
    public bool Done {get; set;}
}

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
}

public partial class Program;

