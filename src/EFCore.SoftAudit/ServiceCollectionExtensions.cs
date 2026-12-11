using EFCore.SoftAudit.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EFCore.SoftAudit;

/// <summary>
/// DI registration for EFCore.SoftAudit in ASP.NET Core applications.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the soft audit services (see <see cref="AddSoftAuditServices"/>) and <typeparamref name="TContext"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="optionsAction">Configures the context, e.g. the database provider.</param>
    /// <param name="configureOptions">Configures <see cref="SoftAuditOptions"/>.</param>
    public static IServiceCollection AddSoftAudit<TContext>(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> optionsAction,
        Action<SoftAuditOptions>? configureOptions = null)
        where TContext : AuditableDbContext
    {
        services.AddSoftAuditServices(configureOptions);
        services.AddDbContext<TContext>(optionsAction);
        return services;
    }

    /// <summary>
    /// Registers <see cref="IHttpContextAccessor"/>, <see cref="ICurrentUserProvider"/> as
    /// <see cref="HttpCurrentUserProvider"/> (scoped) and <see cref="ITimeProvider"/> as
    /// <see cref="SystemTimeProvider"/> (singleton), without registering a context.
    /// </summary>
    /// <remarks>
    /// Providers that are already registered are kept, so your own <see cref="ICurrentUserProvider"/> or
    /// <see cref="ITimeProvider"/> wins whether you register it before or after this call. Use this with <c>AddDbContext((sp, o) =&gt; o.UseSoftAudit(sp))</c>
    /// for contexts that do not derive from <see cref="AuditableDbContext"/>.
    /// </remarks>
    public static IServiceCollection AddSoftAuditServices(
        this IServiceCollection services,
        Action<SoftAuditOptions>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new SoftAuditOptions();
        configureOptions?.Invoke(options);

        services.AddHttpContextAccessor();
        services.AddSoftAuditCore();
        services.TryAddScoped<ICurrentUserProvider>(sp =>
            new HttpCurrentUserProvider(
                sp.GetRequiredService<IHttpContextAccessor>(),
                options.UserClaimType));
        return services;
    }
}
