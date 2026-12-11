namespace EFCore.SoftAudit.Interfaces;

/// <summary>
/// Marks an entity that is soft-deleted: removing it sets <see cref="IsDeleted"/> instead of deleting the row,
/// and a global query filter hides it from queries.
/// </summary>
public interface ISoftDeletable
{
    /// <summary>Whether the entity has been soft-deleted.</summary>
    bool IsDeleted { get; set; }

    /// <summary>UTC time of the soft delete, or <see langword="null"/> if the entity is not deleted.</summary>
    DateTime? DeletedAt { get; set; }

    /// <summary>Id of the user who soft-deleted the entity, from <see cref="ICurrentUserProvider"/>.</summary>
    string? DeletedBy { get; set; }
}
