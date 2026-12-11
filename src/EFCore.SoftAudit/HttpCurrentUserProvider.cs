using System.Security.Claims;
using EFCore.SoftAudit.Interfaces;
using Microsoft.AspNetCore.Http;

namespace EFCore.SoftAudit;

/// <summary>
/// <see cref="ICurrentUserProvider"/> that reads the user id from a claim of the current HTTP request's user.
/// </summary>
/// <param name="accessor">Accessor for the current <see cref="HttpContext"/>.</param>
/// <param name="claimType">The claim holding the user id; <see cref="ClaimTypes.NameIdentifier"/> by default.</param>
public class HttpCurrentUserProvider(
    IHttpContextAccessor accessor,
    string claimType = ClaimTypes.NameIdentifier) : ICurrentUserProvider
{
    /// <inheritdoc />
    public string? GetCurrentUserId() =>
        accessor.HttpContext?.User?.FindFirst(claimType)?.Value;
}
