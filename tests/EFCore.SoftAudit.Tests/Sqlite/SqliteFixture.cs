using EFCore.SoftAudit.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EFCore.SoftAudit.Tests.Sqlite;

/// <summary>An in-memory SQLite database that lives as long as the test.</summary>
public sealed class SqliteDatabase : IDisposable
{
    public static readonly DateTime CreatedUtc = new(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime LaterUtc = new(2026, 2, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SqliteDatabase()
    {
        _connection.Open();
        using var db = Auditable();
        db.Database.EnsureCreated();
    }

    public List<string> Sql { get; } = [];

    public SqliteAuditableContext Auditable(
        DateTime? now = null, string? user = "user-1", int tenantId = 1)
    {
        var options = new DbContextOptionsBuilder<SqliteAuditableContext>()
            .UseSqlite(_connection)
            .LogTo(Sql.Add, [RelationalEventId.CommandExecuted])
            .Options;
        return new SqliteAuditableContext(
            options,
            user is null ? null : new FakeUserProvider(user),
            new FakeTimeProvider(now ?? CreatedUtc),
            tenantId);
    }

    public SqlitePlainContext Plain(DateTime? now = null, string? user = "user-1")
    {
        var options = new DbContextOptionsBuilder<SqlitePlainContext>()
            .UseSqlite(_connection)
            .UseSoftAudit(
                user is null ? null : new FakeUserProvider(user),
                new FakeTimeProvider(now ?? CreatedUtc))
            .Options;
        return new SqlitePlainContext(options);
    }

    public void Dispose() => _connection.Dispose();
}
