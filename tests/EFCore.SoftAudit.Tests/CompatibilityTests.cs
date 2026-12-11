using EFCore.SoftAudit.Interfaces;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.SoftAudit.Tests;

public sealed class CompatibilityTests
{
    [Theory]
    [InlineData(typeof(IAuditable))]
    [InlineData(typeof(ISoftDeletable))]
    [InlineData(typeof(ICurrentUserProvider))]
    [InlineData(typeof(ITimeProvider))]
    [InlineData(typeof(SystemTimeProvider))]
    [InlineData(typeof(SoftDeleteQueryableExtensions))]
    public void TypesMovedToCore_ShouldBeForwardedFromMainAssembly(Type type)
    {
        type.Assembly.GetName().Name.Should().Be("EFCore.SoftAudit.Core");
        typeof(AuditableDbContext).Assembly.GetForwardedTypes().Should().Contain(type);
        type.Namespace.Should().StartWith("EFCore.SoftAudit");
    }

    [Fact]
    public void AddSoftAudit_ShouldKeepTimeProviderRegisteredBefore()
    {
        var services = new ServiceCollection();
        var mine = new FakeTimeProvider(new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        services.AddSingleton<ITimeProvider>(mine);
        services.AddSoftAudit<TestDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));

        services.BuildServiceProvider().GetRequiredService<ITimeProvider>().Should().BeSameAs(mine);
    }

    [Fact]
    public void AddSoftAudit_ShouldKeepUserProviderRegisteredBefore()
    {
        var services = new ServiceCollection();
        services.AddScoped<ICurrentUserProvider>(_ => new FakeUserProvider("worker"));
        services.AddSoftAudit<TestDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));

        using var scope = services.BuildServiceProvider().CreateScope();
        scope.ServiceProvider.GetRequiredService<ICurrentUserProvider>().GetCurrentUserId().Should().Be("worker");
    }

    [Fact]
    public void SystemTimeProvider_ShouldUseRegisteredSystemTimeProvider()
    {
        var fake = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(
            new DateTimeOffset(2031, 3, 4, 5, 6, 7, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(fake);
        services.AddSoftAuditCore();

        var provider = services.BuildServiceProvider().GetRequiredService<ITimeProvider>();
        provider.Should().BeOfType<SystemTimeProvider>();
        provider.UtcNow.Should().Be(new DateTime(2031, 3, 4, 5, 6, 7, DateTimeKind.Utc));
    }

    [Fact]
    public async Task AddSoftAuditServices_WithUseSoftAudit_ShouldWorkForPlainContext()
    {
        var databaseName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new Microsoft.Extensions.Time.Testing.FakeTimeProvider(
            new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        services.AddSoftAuditServices();
        services.AddDbContext<PlainInMemoryContext>((sp, o) => o
            .UseInMemoryDatabase(databaseName)
            .UseSoftAudit(sp));

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlainInMemoryContext>();

        var order = new TestOrder { Name = "x" };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        order.CreatedAt.Should().Be(new DateTime(2031, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        order.CreatedBy.Should().BeNull(); // no HttpContext

        db.Orders.Remove(order);
        await db.SaveChangesAsync();
        (await db.Orders.CountAsync()).Should().Be(0);
        (await db.Orders.WithDeleted().CountAsync()).Should().Be(1);
    }

    private sealed class PlainInMemoryContext(DbContextOptions<PlainInMemoryContext> options) : DbContext(options)
    {
        public DbSet<TestOrder> Orders => Set<TestOrder>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.ApplySoftDeleteQueryFilters();
    }
}
