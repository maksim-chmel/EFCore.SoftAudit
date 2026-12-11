using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit;

/// <summary>
/// Restore helpers for soft-deleted entities, usable with any <see cref="DbContext"/>.
/// </summary>
public static class SoftDeleteDbContextExtensions
{
    /// <summary>
    /// Clears <c>IsDeleted</c>, <c>DeletedAt</c> and <c>DeletedBy</c> and marks only those properties as modified,
    /// so the next <c>SaveChanges</c> persists the restore. Related entities are not touched.
    /// If the entity also implements <see cref="IAuditable"/>, <c>UpdatedAt</c>/<c>UpdatedBy</c> are stamped on save.
    /// </summary>
    public static void Restore<TEntity>(this DbContext context, TEntity entity)
        where TEntity : class, ISoftDeletable
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(entity);
        SoftAuditRules.Restore(context, entity);
    }

    /// <summary>Restores each entity in <paramref name="entities"/>; see <see cref="Restore{TEntity}"/>.</summary>
    public static void RestoreRange<TEntity>(this DbContext context, IEnumerable<TEntity> entities)
        where TEntity : class, ISoftDeletable
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(entities);
        foreach (var entity in entities)
            context.Restore(entity);
    }
}
