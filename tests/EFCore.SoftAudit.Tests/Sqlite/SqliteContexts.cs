using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit.Tests.Sqlite;

/// <summary>Context derived from AuditableDbContext, as existing users write it.</summary>
public sealed class SqliteAuditableContext(
    DbContextOptions<SqliteAuditableContext> options,
    ICurrentUserProvider? currentUserProvider = null,
    ITimeProvider? timeProvider = null,
    int tenantId = 1)
    : AuditableDbContext(options, currentUserProvider, timeProvider)
{
    public int TenantId { get; } = tenantId;

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();
    public DbSet<Animal> Animals => Set<Animal>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<TenantDocument> Documents => Set<TenantDocument>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Typical user code: base first, then an own filter on a soft-deletable entity.
        // Before 1.3.0 this replaced the soft-delete filter.
        base.OnModelCreating(modelBuilder);
        SqliteModelConfiguration.Configure(modelBuilder);
        modelBuilder.Entity<TenantDocument>().HasQueryFilter(d => d.TenantId == TenantId);
    }
}

/// <summary>Plain DbContext using the interceptor and the convention, no base class.</summary>
public sealed class SqlitePlainContext(DbContextOptions<SqlitePlainContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();
    public DbSet<Animal> Animals => Set<Animal>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => SqliteModelConfiguration.Configure(modelBuilder);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        => configurationBuilder.AddSoftDeleteQueryFilters();
}
