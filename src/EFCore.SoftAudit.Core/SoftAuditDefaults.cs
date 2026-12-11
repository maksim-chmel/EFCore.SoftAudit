namespace EFCore.SoftAudit;

/// <summary>
/// Names used by EFCore.SoftAudit in the EF Core model.
/// </summary>
public static class SoftAuditDefaults
{
    /// <summary>
    /// Name of the soft-delete query filter on EF Core 10 and later, where query filters can be named.
    /// Use it to ignore only this filter: <c>query.IgnoreQueryFilters([SoftAuditDefaults.SoftDeleteFilterName])</c>.
    /// </summary>
    public const string SoftDeleteFilterName = "EFCore.SoftAudit.SoftDelete";
}
