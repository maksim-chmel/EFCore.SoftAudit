using EFCore.SoftAudit.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit;

/// <summary>
/// Base <see cref="DbContext"/> that fills audit fields on <see cref="IAuditable"/> entities, turns deletes of
/// <see cref="ISoftDeletable"/> entities into soft deletes and hides soft-deleted entities from queries.
/// </summary>
/// <remarks>
/// If your context must derive from another class (for example <c>IdentityDbContext</c>), use
/// <c>options.UseSoftAudit(sp)</c> and <c>configurationBuilder.AddSoftDeleteQueryFilters()</c> instead.
/// </remarks>
/// <param name="options">The options for this context.</param>
/// <param name="currentUserProvider">Source of the user id; user fields stay <see langword="null"/> when absent.</param>
/// <param name="timeProvider">Source of the time; <see cref="DateTime.UtcNow"/> when absent.</param>
public abstract class AuditableDbContext(
    DbContextOptions options,
    ICurrentUserProvider? currentUserProvider = null,
    ITimeProvider? timeProvider = null)
    : DbContext(options), IAppliesSoftAuditRules
{
    /// <summary>Creates the context with the current user taken from <paramref name="httpContextAccessor"/>.</summary>
    [Obsolete("Use the constructor with ICurrentUserProvider and ITimeProvider. Register them via AddSoftAudit<TContext>() in your DI setup.")]
    protected AuditableDbContext(DbContextOptions options, IHttpContextAccessor? httpContextAccessor)
        : this(options, httpContextAccessor != null ? new HttpCurrentUserProvider(httpContextAccessor) : null) {}

    private void ApplyAuditRules()
        => SoftAuditRules.Apply(
            this,
            currentUserProvider?.GetCurrentUserId(),
            timeProvider?.UtcNow ?? DateTime.UtcNow);

    /// <inheritdoc />
    public override int SaveChanges()
    {
        ApplyAuditRules();
        return base.SaveChanges();
    }

    /// <inheritdoc />
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditRules();
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyAuditRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Clears <c>IsDeleted</c>, <c>DeletedAt</c> and <c>DeletedBy</c> and marks only those properties as modified,
    /// so the next <c>SaveChanges</c> persists the restore. Related entities are not touched.
    /// If the entity also implements <see cref="IAuditable"/>, <c>UpdatedAt</c>/<c>UpdatedBy</c> are stamped on save.
    /// </summary>
    public void Restore<TEntity>(TEntity entity)
        where TEntity : class, ISoftDeletable
        => SoftDeleteDbContextExtensions.Restore(this, entity);

    /// <summary>Restores each entity in <paramref name="entities"/>; see <see cref="Restore{TEntity}"/>.</summary>
    public void RestoreRange<TEntity>(IEnumerable<TEntity> entities)
        where TEntity : class, ISoftDeletable
        => SoftDeleteDbContextExtensions.RestoreRange(this, entities);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplySoftDeleteQueryFilters();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Re-applies the soft-delete filters after <c>OnModelCreating</c>, so a query filter that a derived context
    /// configures on an <see cref="ISoftDeletable"/> entity is combined with the soft-delete filter instead of
    /// replacing it. If you override this method, call <c>base.ConfigureConventions</c>.
    /// </remarks>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.AddSoftDeleteQueryFilters();
    }
}
