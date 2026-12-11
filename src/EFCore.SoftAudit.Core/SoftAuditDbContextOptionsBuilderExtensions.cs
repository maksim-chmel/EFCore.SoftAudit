using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.SoftAudit;

/// <summary>
/// Adds soft delete and audit support to any <see cref="DbContext"/> through its options.
/// </summary>
public static class SoftAuditDbContextOptionsBuilderExtensions
{
    /// <summary>
    /// Adds a <see cref="SoftAuditSaveChangesInterceptor"/> that uses the <see cref="ICurrentUserProvider"/>
    /// and <see cref="ITimeProvider"/> registered in <paramref name="serviceProvider"/>, if any.
    /// </summary>
    /// <example>
    /// <code>
    /// services.AddDbContext&lt;AppDbContext&gt;((sp, options) => options
    ///     .UseNpgsql(connectionString)
    ///     .UseSoftAudit(sp));
    /// </code>
    /// Also call <c>modelBuilder.ApplySoftDeleteQueryFilters()</c> in <c>OnModelCreating</c>.
    /// </example>
    public static DbContextOptionsBuilder UseSoftAudit(
        this DbContextOptionsBuilder optionsBuilder,
        IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        ArgumentNullException.ThrowIfNull(serviceProvider);

        return optionsBuilder.UseSoftAudit(
            serviceProvider.GetService<ICurrentUserProvider>(),
            serviceProvider.GetService<ITimeProvider>());
    }

    /// <summary>
    /// Adds a <see cref="SoftAuditSaveChangesInterceptor"/> with the given providers.
    /// </summary>
    public static DbContextOptionsBuilder UseSoftAudit(
        this DbContextOptionsBuilder optionsBuilder,
        ICurrentUserProvider? currentUserProvider = null,
        ITimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        return optionsBuilder.AddInterceptors(new SoftAuditSaveChangesInterceptor(currentUserProvider, timeProvider));
    }

    /// <summary>
    /// Adds a <see cref="SoftAuditSaveChangesInterceptor"/> that uses the <see cref="ICurrentUserProvider"/>
    /// and <see cref="ITimeProvider"/> registered in <paramref name="serviceProvider"/>, if any.
    /// </summary>
    public static DbContextOptionsBuilder<TContext> UseSoftAudit<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        IServiceProvider serviceProvider)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseSoftAudit(serviceProvider);

    /// <summary>
    /// Adds a <see cref="SoftAuditSaveChangesInterceptor"/> with the given providers.
    /// </summary>
    public static DbContextOptionsBuilder<TContext> UseSoftAudit<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        ICurrentUserProvider? currentUserProvider = null,
        ITimeProvider? timeProvider = null)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseSoftAudit(currentUserProvider, timeProvider);
}
