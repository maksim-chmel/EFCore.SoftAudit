using System.Security.Claims;

namespace EFCore.SoftAudit;

/// <summary>
/// Options for <c>AddSoftAudit</c>.
/// </summary>
public class SoftAuditOptions
{
    /// <summary>
    /// The claim that <see cref="HttpCurrentUserProvider"/> reads the user id from.
    /// Default: <see cref="ClaimTypes.NameIdentifier"/>.
    /// </summary>
    public string UserClaimType { get; set; } = ClaimTypes.NameIdentifier;
}
