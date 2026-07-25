namespace RawWorld.API.Tests;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;

/// <summary>
/// A throwaway Sqlite ":memory:" database per test. Unlike EF Core's InMemory provider,
/// Sqlite actually supports transactions and ExecuteUpdate, so it can exercise the
/// concurrency-safety code paths (OrderService uses both) instead of skipping them.
/// </summary>
public sealed class SqliteTestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    public AppDbContext Context { get; }

    public SqliteTestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Context = NewContext();
        Context.Database.EnsureCreated();
    }

    /// <summary>A second, independent DbContext sharing the same in-memory database --
    /// used to simulate two concurrent requests each with their own scoped context.</summary>
    public AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
