using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit.Tests.Sqlite;

public class Customer : ISoftDeletable, IAuditable
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Address Address { get; set; } = new();
    public List<Phone> Phones { get; set; } = [];
    public List<CustomerOrder> Orders { get; set; } = [];

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
}

public class Address
{
    public string Street { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
}

public class Phone
{
    public string Number { get; set; } = string.Empty;
}

public class CustomerOrder : IAuditable
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string Product { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
}

// TPH hierarchy whose root is not soft-deletable, but one derived type is.
public abstract class Animal
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class Dog : Animal, ISoftDeletable
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}

public class Cat : Animal;

// TPH hierarchy whose root is soft-deletable.
public class Vehicle : ISoftDeletable
{
    public int Id { get; set; }
    public string Model { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}

public class Car : Vehicle
{
    public int Doors { get; set; }
}

public class TenantDocument : ISoftDeletable
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}

internal static class SqliteModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(b =>
        {
            b.OwnsOne(c => c.Address);
            b.OwnsMany(c => c.Phones, p =>
            {
                p.ToTable("CustomerPhones");
                p.Property<int>("Id");
                p.HasKey("Id");
            });
            b.HasMany(c => c.Orders).WithOne().HasForeignKey(o => o.CustomerId);
        });
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Dog>();
        modelBuilder.Entity<Cat>();
        modelBuilder.Entity<Vehicle>();
        modelBuilder.Entity<Car>();
    }
}
