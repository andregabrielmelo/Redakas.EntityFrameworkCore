using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Redakas.EntityFrameworkCore.Tests.PostgresFixture))]

namespace Redakas.EntityFrameworkCore.Tests;

/// <summary>One Postgres container for the test run; every test gets a database of its own.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(
        "postgres:18.3"
    ).Build();

    public ValueTask InitializeAsync() => new(_container.StartAsync());

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    public string NewDatabase() =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"redakas_{Guid.NewGuid():N}",
        }.ConnectionString;
}
