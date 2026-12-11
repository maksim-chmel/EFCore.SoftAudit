namespace EFCore.SoftAudit.Interfaces;

/// <summary>
/// Supplies the id of the current user for the <c>CreatedBy</c>, <c>UpdatedBy</c> and <c>DeletedBy</c> fields.
/// </summary>
public interface ICurrentUserProvider
{
    /// <summary>Returns the current user's id, or <see langword="null"/> when there is no user.</summary>
    string? GetCurrentUserId();
}
