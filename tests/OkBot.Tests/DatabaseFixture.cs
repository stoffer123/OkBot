using Npgsql;
using Pgvector.Npgsql;
using Testcontainers.PostgreSql;

namespace OkBot.Tests;

/// <summary>
/// Starter en midlertidig PostgreSQL med pgvector i Docker og opretter skemaet fra db/schema.sql.
/// Containeren deles af alle tests i klassen og smides væk bagefter. Kræver, at Docker kører.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // Skemaet køres, før datakilden bygges, så typen "vector" findes, når Npgsql slår den op.
        await using (var conn = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(File.ReadAllText("db/schema.sql"), conn);
            await cmd.ExecuteNonQueryAsync();
        }

        var builder = new NpgsqlDataSourceBuilder(_container.GetConnectionString());
        builder.UseVector();
        DataSource = builder.Build();
    }

    /// <summary>Tømmer databasen, så hver test starter forfra.</summary>
    public async Task NulstilAsync()
    {
        await using var cmd = DataSource.CreateCommand("TRUNCATE documents RESTART IDENTITY CASCADE");
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await _container.DisposeAsync();
    }
}
