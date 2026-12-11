using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit;

/// <summary>
/// Query helpers for <see cref="ISoftDeletable"/> entities.
/// </summary>
public static class SoftDeleteQueryableExtensions
{
    /// <summary>
    /// Includes soft-deleted entities in the results.
    /// </summary>
    /// <remarks>
    /// Calls <c>IgnoreQueryFilters()</c>, which removes <b>all</b> global query filters for the query,
    /// not only the soft-delete filter. On EF Core 10 you can ignore just the soft-delete filter with
    /// <c>IgnoreQueryFilters([SoftAuditDefaults.SoftDeleteFilterName])</c>.
    /// </remarks>
    public static IQueryable<T> WithDeleted<T>(this IQueryable<T> source)
        where T : class, ISoftDeletable
        => source.IgnoreQueryFilters();

    /// <summary>
    /// Returns only soft-deleted entities.
    /// </summary>
    /// <remarks>Like <see cref="WithDeleted{T}"/>, this removes all global query filters for the query.</remarks>
    public static IQueryable<T> OnlyDeleted<T>(this IQueryable<T> source)
        where T : class, ISoftDeletable
        => source.IgnoreQueryFilters().Where(x => x.IsDeleted);
}
