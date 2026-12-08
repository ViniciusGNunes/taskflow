


using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

public class TasksApiTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg =
        new PostgreSqlBuilder().WithImage("postgres:17").Build();
    private WebApplicationFactory<Program> _factory = null!;

    public async Task InitializeAsync()
    {
        await _pg.StartAsync();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder( b =>
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<DbContextOptions<AppDb>>();
                s.AddDbContext<AppDb>(o =>
                    o.UseNpgsql(_pg.GetConnectionString()));
                s.RemoveAll<IDistributedCache>();
                s.AddDistributedMemoryCache();
            }));
    }
    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _pg.DisposeAsync();
    }

    [Fact]
    public async Task Post_then_get_returns_created_task()
    {
        var client = _factory.CreateClient();

        var post = await client.PostAsJsonAsync("/tasks", new { title = "Estudar Docker"});
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);

        var tasks = await client.GetFromJsonAsync<List<TaskItem>>("/tasks");
        Assert.Contains(tasks!, t => t.Title == "Estudar Docker");
    }

    [Fact]
    public async Task Post_with_empty_title_returns_400()
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/tasks", new {title = ""});
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}


