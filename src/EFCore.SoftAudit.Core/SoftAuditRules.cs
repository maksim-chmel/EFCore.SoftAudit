using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EFCore.SoftAudit;

/// <summary>
/// Implemented by contexts that apply <see cref="SoftAuditRules"/> themselves (<c>AuditableDbContext</c>),
/// so that <see cref="SoftAuditSaveChangesInterceptor"/> does not apply them a second time.
/// </summary>
internal interface IAppliesSoftAuditRules;

/// <summary>
/// The audit and soft-delete rules applied to the change tracker before <c>SaveChanges</c>.
/// Shared by <c>AuditableDbContext</c> and <see cref="SoftAuditSaveChangesInterceptor"/>.
/// </summary>
internal static class SoftAuditRules
{
    public static void Apply(DbContext context, string? currentUser, DateTime utcNow)
    {
        // Entries() runs DetectChanges; materialize it because the loop changes entry states.
        var entries = context.ChangeTracker.Entries().ToList();

        foreach (var entry in entries)
        {
            switch (entry.State)
            {
                case EntityState.Added when entry.Entity is IAuditable auditable:
                    auditable.CreatedAt = utcNow;
                    auditable.CreatedBy = currentUser;
                    break;

                case EntityState.Deleted when entry.Entity is ISoftDeletable deletable:
                    SoftDelete(entry, deletable, currentUser, utcNow);
                    break;

                case EntityState.Modified when entry.Entity is IAuditable auditable
                                               && entry.Entity is not ISoftDeletable { IsDeleted: true }:
                    auditable.UpdatedAt = utcNow;
                    auditable.UpdatedBy = currentUser;
                    MarkModified(entry, nameof(IAuditable.UpdatedAt), nameof(IAuditable.UpdatedBy));
                    ProtectCreationFields(entry);
                    break;
            }
        }
    }

    public static void Restore(DbContext context, ISoftDeletable entity)
    {
        var entry = context.Entry(entity);

        // Unlike DbContext.Update, this touches only the entity itself, never the graph reachable from it.
        switch (entry.State)
        {
            case EntityState.Detached:
                entry.State = entry.IsKeySet ? EntityState.Unchanged : EntityState.Added;
                break;
            case EntityState.Deleted:
                entry.State = EntityState.Unchanged;
                break;
        }

        entity.IsDeleted = false;
        entity.DeletedAt = null;
        entity.DeletedBy = null;

        if (entry.State != EntityState.Added)
        {
            MarkModified(entry,
                nameof(ISoftDeletable.IsDeleted),
                nameof(ISoftDeletable.DeletedAt),
                nameof(ISoftDeletable.DeletedBy));
        }
    }

    private static void SoftDelete(EntityEntry entry, ISoftDeletable deletable, string? currentUser, DateTime utcNow)
    {
        // Turn the DELETE into an UPDATE. Setting Modified marks every property as modified,
        // so un-mark the ones whose value did not actually change: the UPDATE then writes only
        // the soft-delete columns (plus anything the caller really changed before Remove).
        entry.State = EntityState.Modified;
        foreach (var property in entry.Properties)
        {
            if (property.Metadata.IsPrimaryKey() || !property.IsModified)
                continue;

            var comparer = property.Metadata.GetValueComparer();
            if (comparer.Equals(property.OriginalValue, property.CurrentValue))
                property.IsModified = false;
        }

        deletable.IsDeleted = true;
        deletable.DeletedAt = utcNow;
        deletable.DeletedBy = currentUser;
        MarkModified(entry,
            nameof(ISoftDeletable.IsDeleted),
            nameof(ISoftDeletable.DeletedAt),
            nameof(ISoftDeletable.DeletedBy));

        // Remove() also marks owned entities (OwnsOne / OwnsMany) as Deleted. The owner row stays,
        // so its owned data must stay too; otherwise EF nulls the owned columns or deletes owned rows.
        KeepOwnedEntities(entry);
    }

    private static void KeepOwnedEntities(EntityEntry owner)
    {
        foreach (var navigationEntry in owner.Navigations)
        {
            if (navigationEntry.Metadata is not INavigation navigation
                || navigation.IsOnDependent
                || !navigation.ForeignKey.IsOwnership)
                continue;

            switch (navigationEntry)
            {
                case ReferenceEntry { TargetEntry: { } target }:
                    KeepOwnedEntity(target);
                    break;
                case CollectionEntry { CurrentValue: { } items }:
                    foreach (var item in items)
                        KeepOwnedEntity(owner.Context.Entry(item));
                    break;
            }
        }
    }

    private static void KeepOwnedEntity(EntityEntry owned)
    {
        if (owned.State != EntityState.Deleted)
            return;

        owned.State = EntityState.Unchanged;
        KeepOwnedEntities(owned);
    }

    /// <summary>
    /// Stops an update from overwriting <c>CreatedAt</c>/<c>CreatedBy</c> with empty values,
    /// e.g. when a detached entity built from a DTO is passed to <c>Update()</c>.
    /// An explicit non-empty value is still written, so deliberate corrections keep working.
    /// </summary>
    private static void ProtectCreationFields(EntityEntry entry)
    {
        var createdAt = FindProperty(entry, nameof(IAuditable.CreatedAt));
        if (createdAt is { IsModified: true, CurrentValue: DateTime value } && value == default)
            KeepOriginal(createdAt);

        var createdBy = FindProperty(entry, nameof(IAuditable.CreatedBy));
        if (createdBy is { IsModified: true, CurrentValue: null })
            KeepOriginal(createdBy);
    }

    private static void KeepOriginal(PropertyEntry property)
    {
        // Put the stored value back on the entity too, so a later DetectChanges does not re-mark it.
        property.CurrentValue = property.OriginalValue;
        property.IsModified = false;
    }

    private static void MarkModified(EntityEntry entry, params string[] propertyNames)
    {
        foreach (var name in propertyNames)
        {
            var property = FindProperty(entry, name);
            if (property is not null)
                property.IsModified = true;
        }
    }

    private static PropertyEntry? FindProperty(EntityEntry entry, string name)
        => entry.Metadata.FindProperty(name) is null ? null : entry.Property(name);
}
