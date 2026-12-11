using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit.Tests.Sqlite;

/// <summary>Behaviour that the InMemory provider cannot show: real SQL, owned types, inheritance, filters.</summary>
public sealed class SqliteSoftAuditTests : IDisposable
{
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private int SeedCustomer()
    {
        using var db = _db.Auditable();
        var customer = new Customer
        {
            Name = "Alice",
            Address = new Address { Street = "Königstraße 1", City = "Stuttgart" },
            Phones = [new Phone { Number = "+49 711 1" }, new Phone { Number = "+49 711 2" }],
            Orders = [new CustomerOrder { Product = "Laptop" }],
        };
        db.Customers.Add(customer);
        db.SaveChanges();
        return customer.Id;
    }

    [Fact]
    public void SoftDelete_ShouldKeepOwnedReferenceAndCollection()
    {
        var id = SeedCustomer();

        using (var db = _db.Auditable(SqliteDatabase.LaterUtc))
        {
            var customer = db.Customers.Single(c => c.Id == id);
            db.Customers.Remove(customer);
            db.SaveChanges();
        }

        using (var db = _db.Auditable())
        {
            var customer = db.Customers.WithDeleted().Single(c => c.Id == id);
            customer.IsDeleted.Should().BeTrue();
            customer.Address.Street.Should().Be("Königstraße 1");
            customer.Address.City.Should().Be("Stuttgart");
            customer.Phones.Select(p => p.Number).Should().BeEquivalentTo("+49 711 1", "+49 711 2");
        }
    }

    [Fact]
    public void SoftDelete_ShouldUpdateOnlySoftDeleteColumns()
    {
        var id = SeedCustomer();

        using var db = _db.Auditable(SqliteDatabase.LaterUtc);
        var customer = db.Customers.Single(c => c.Id == id);
        _db.Sql.Clear();

        db.Customers.Remove(customer);
        db.SaveChanges();

        var update = _db.Sql.Single(s => s.Contains("UPDATE \"Customers\""));
        update.Should().Contain("\"IsDeleted\"").And.Contain("\"DeletedAt\"").And.Contain("\"DeletedBy\"");
        update.Should().NotContain("\"Name\"").And.NotContain("\"CreatedAt\"").And.NotContain("\"Address_");
        _db.Sql.Should().NotContain(s => s.Contains("DELETE"));
    }

    [Fact]
    public void SoftDelete_ShouldNotOverwriteChangesMadeConcurrently()
    {
        var id = SeedCustomer();

        using var first = _db.Auditable(SqliteDatabase.LaterUtc);
        var stale = first.Customers.Single(c => c.Id == id);

        using (var second = _db.Auditable())
        {
            second.Customers.Single(c => c.Id == id).Name = "Alice Renamed";
            second.SaveChanges();
        }

        first.Customers.Remove(stale);
        first.SaveChanges();

        using var check = _db.Auditable();
        check.Customers.WithDeleted().Single(c => c.Id == id).Name.Should().Be("Alice Renamed");
    }

    [Fact]
    public void SoftDelete_ShouldStillWriteChangesMadeBeforeRemove()
    {
        var id = SeedCustomer();

        using (var db = _db.Auditable(SqliteDatabase.LaterUtc))
        {
            var customer = db.Customers.Single(c => c.Id == id);
            customer.Name = "Alice (closed)";
            db.Customers.Remove(customer);
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        check.Customers.WithDeleted().Single(c => c.Id == id).Name.Should().Be("Alice (closed)");
    }

    [Fact]
    public void SoftDelete_OfDetachedEntity_ShouldWork()
    {
        var id = SeedCustomer();

        using (var db = _db.Auditable(SqliteDatabase.LaterUtc, user: "admin"))
        {
            db.Customers.Remove(new Customer { Id = id });
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        var customer = check.Customers.WithDeleted().Single(c => c.Id == id);
        customer.IsDeleted.Should().BeTrue();
        customer.DeletedBy.Should().Be("admin");
        customer.DeletedAt.Should().Be(SqliteDatabase.LaterUtc);
        customer.Name.Should().Be("Alice");
    }

    [Fact]
    public void Update_OfDetachedEntity_ShouldNotOverwriteCreatedFields()
    {
        var id = SeedCustomer();

        using (var db = _db.Auditable(SqliteDatabase.LaterUtc, user: "editor"))
        {
            // A DTO-style entity: CreatedAt/CreatedBy are empty.
            var fromDto = new Customer
            {
                Id = id,
                Name = "Alice Updated",
                Address = new Address { Street = "Königstraße 1", City = "Stuttgart" },
            };
            db.Customers.Update(fromDto);
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        var customer = check.Customers.Single(c => c.Id == id);
        customer.Name.Should().Be("Alice Updated");
        customer.CreatedAt.Should().Be(SqliteDatabase.CreatedUtc);
        customer.CreatedBy.Should().Be("user-1");
        customer.UpdatedAt.Should().Be(SqliteDatabase.LaterUtc);
        customer.UpdatedBy.Should().Be("editor");
    }

    [Fact]
    public void Update_WithExplicitCreatedAt_ShouldStillWriteIt()
    {
        var id = SeedCustomer();
        var corrected = new DateTime(2025, 12, 24, 0, 0, 0, DateTimeKind.Utc);

        using (var db = _db.Auditable(SqliteDatabase.LaterUtc))
        {
            db.Customers.Single(c => c.Id == id).CreatedAt = corrected;
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        check.Customers.Single(c => c.Id == id).CreatedAt.Should().Be(corrected);
    }

    [Fact]
    public void Restore_ShouldNotTouchRelatedEntities()
    {
        var id = SeedCustomer();
        using (var db = _db.Auditable())
        {
            db.Customers.Remove(db.Customers.Single(c => c.Id == id));
            db.SaveChanges();
        }

        Customer detached;
        using (var db = _db.Auditable())
            detached = db.Customers.WithDeleted().Include(c => c.Orders).AsNoTracking().Single(c => c.Id == id);

        using (var db = _db.Auditable(SqliteDatabase.LaterUtc))
        {
            db.Restore(detached);
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        var customer = check.Customers.Include(c => c.Orders).Single(c => c.Id == id);
        customer.IsDeleted.Should().BeFalse();
        customer.UpdatedAt.Should().Be(SqliteDatabase.LaterUtc);
        customer.Orders.Should().ContainSingle().Which.UpdatedAt.Should().BeNull();
    }

    [Fact]
    public void QueryFilter_ShouldWork_WhenOnlyDerivedTypeIsSoftDeletable()
    {
        using (var db = _db.Auditable())
        {
            db.Animals.AddRange(new Dog { Name = "Rex" }, new Dog { Name = "Bello" }, new Cat { Name = "Tom" });
            db.SaveChanges();
            db.Animals.Remove(db.Animals.OfType<Dog>().Single(d => d.Name == "Rex"));
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        check.Animals.Select(a => a.Name).ToList().Should().BeEquivalentTo("Bello", "Tom");
        check.Animals.OfType<Dog>().WithDeleted().Should().HaveCount(2);
    }

    [Fact]
    public void QueryFilter_ShouldWork_ForTphHierarchyWithSoftDeletableRoot()
    {
        using (var db = _db.Auditable())
        {
            db.Vehicles.AddRange(new Vehicle { Model = "Bike" }, new Car { Model = "Golf", Doors = 5 });
            db.SaveChanges();
            db.Vehicles.Remove(db.Vehicles.OfType<Car>().Single());
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        check.Vehicles.Select(v => v.Model).ToList().Should().Equal("Bike");
        check.Vehicles.OnlyDeleted().Select(v => v.Model).ToList().Should().Equal("Golf");
    }

    [Fact]
    public void UserQueryFilter_ShouldBeCombinedWithSoftDeleteFilter()
    {
        using (var db = _db.Auditable())
        {
            db.Documents.AddRange(
                new TenantDocument { TenantId = 1, Title = "mine" },
                new TenantDocument { TenantId = 1, Title = "mine, deleted" },
                new TenantDocument { TenantId = 2, Title = "other tenant" });
            db.SaveChanges();
            db.Documents.Remove(db.Documents.Single(d => d.Title == "mine, deleted"));
            db.SaveChanges();
        }

        using var tenant1 = _db.Auditable(tenantId: 1);
        tenant1.Documents.Select(d => d.Title).ToList().Should().Equal("mine");

        using var tenant2 = _db.Auditable(tenantId: 2);
        tenant2.Documents.Select(d => d.Title).ToList().Should().Equal("other tenant");
    }
}
