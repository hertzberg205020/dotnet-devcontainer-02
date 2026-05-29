using System.Data;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

public class PostgresIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16")
        .WithDatabase("test_db")
        .WithUsername("test_user")
        .WithPassword("test_pass")
        .Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Can_Connect_To_Postgres()
    {
        var connStr = _postgres.GetConnectionString();
        // Testcontainers 自動處理 host override，這個連線字串可以直接用
        await using var conn = new NpgsqlConnection(connStr);
        await conn.OpenAsync();
        Assert.Equal(ConnectionState.Open, conn.State);
    }
}
