using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit.Tests.Sqlite;

/// <summary>A plain DbContext with UseSoftAudit() and AddSoftDeleteQueryFilters(), no AuditableDbContext.</summary>
public sealed class InterceptorTests : IDisposable
{
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task PlainContext_ShouldStampAuditFields()
    {
        int id;
        await using (var db = _db.Plain(SqliteDatabase.CreatedUtc, "creator"))
        {
            var customer = new Customer { Name = "Bob" };
            db.Customers.Add(customer);
            await db.SaveChangesAsync();
            id = customer.Id;
            customer.CreatedAt.Should().Be(SqliteDatabase.CreatedUtc);
            customer.CreatedBy.Should().Be("creator");
        }

        await using (var db = _db.Plain(SqliteDatabase.LaterUtc, "editor"))
        {
            db.Customers.Single(c => c.Id == id).Name = "Bobby";
            db.SaveChanges();
        }

        await using var check = _db.Plain();
        var stored = check.Customers.Single(c => c.Id == id);
        stored.UpdatedAt.Should().Be(SqliteDatabase.LaterUtc);
        stored.UpdatedBy.Should().Be("editor");
    }

    [Fact]
    public async Task PlainContext_ShouldSoftDeleteHideAndRestore()
    {
        int id;
        await using (var db = _db.Plain())
        {
            var customer = new Customer { Name = "Bob" };
            db.Customers.Add(customer);
            await db.SaveChangesAsync();
            id = customer.Id;

            db.Customers.Remove(customer);
            await db.SaveChangesAsync();
        }

        await using (var db = _db.Plain())
        {
            db.Customers.Should().BeEmpty();
            var deleted = db.Customers.OnlyDeleted().Single();
            deleted.Id.Should().Be(id);

            db.Restore(deleted);
            await db.SaveChangesAsync();
        }

        await using var check = _db.Plain();
        check.Customers.Should().ContainSingle(c => c.Id == id);
    }

    [Fact]
    public void PlainContext_ShouldFilterDerivedSoftDeletableTypes()
    {
        using (var db = _db.Plain())
        {
            db.Animals.AddRange(new Dog { Name = "Rex" }, new Cat { Name = "Tom" });
            db.SaveChanges();
            db.Animals.Remove(db.Animals.OfType<Dog>().Single());
            db.SaveChanges();
        }

        using var check = _db.Plain();
        check.Animals.Select(a => a.Name).ToList().Should().Equal("Tom");
    }

    [Fact]
    public void Interceptor_ShouldNotRunTwice_ForAuditableDbContext()
    {
        // AuditableDbContext plus UseSoftAudit(): the context applies the rules, the interceptor skips them.
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseSoftAudit(new FakeUserProvider("interceptor"), new FakeTimeProvider(SqliteDatabase.LaterUtc))
            .Options;
        using var db = new TestDbContext(options, new FakeUserProvider("context"), new FakeTimeProvider(SqliteDatabase.CreatedUtc));

        var order = new TestOrder { Name = "x" };
        db.Orders.Add(order);
        db.SaveChanges();

        order.CreatedBy.Should().Be("context");
        order.CreatedAt.Should().Be(SqliteDatabase.CreatedUtc);
    }
}
