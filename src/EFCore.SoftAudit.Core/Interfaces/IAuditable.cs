namespace EFCore.SoftAudit.Interfaces;

/// <summary>
/// Marks an entity whose creation and modification are stamped automatically on <c>SaveChanges</c>.
/// </summary>
public interface IAuditable
{
    /// <summary>UTC time the entity was inserted. Set once, on insert.</summary>
    DateTime CreatedAt { get; set; }

    /// <summary>UTC time of the last update, or <see langword="null"/> if the entity was never updated.</summary>
    DateTime? UpdatedAt { get; set; }

    /// <summary>Id of the user who inserted the entity, from <see cref="ICurrentUserProvider"/>.</summary>
    string? CreatedBy { get; set; }

    /// <summary>Id of the user who last updated the entity, from <see cref="ICurrentUserProvider"/>.</summary>
    string? UpdatedBy { get; set; }
}
