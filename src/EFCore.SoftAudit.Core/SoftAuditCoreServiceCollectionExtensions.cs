using EFCore.SoftAudit.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EFCore.SoftAudit;

/// <summary>
/// DI registration for soft audit services that do not depend on ASP.NET Core.
/// </summary>
public static class SoftAuditCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ITimeProvider"/> as <see cref="SystemTimeProvider"/>, backed by the registered
    /// <see cref="TimeProvider"/> if there is one. Existing <see cref="ITimeProvider"/> registrations are kept.
    /// Register your own <see cref="ICurrentUserProvider"/> for background services, workers and console apps.
    /// </summary>
    public static IServiceCollection AddSoftAuditCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<ITimeProvider>(sp => new SystemTimeProvider(sp.GetService<TimeProvider>()));
        return services;
    }
}
