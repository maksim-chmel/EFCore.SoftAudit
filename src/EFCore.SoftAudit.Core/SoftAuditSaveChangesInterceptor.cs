using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EFCore.SoftAudit;

/// <summary>
/// Applies audit fields and soft delete on <c>SaveChanges</c> for any <see cref="DbContext"/>,
/// without inheriting from <c>AuditableDbContext</c>. Register it with
/// <see cref="SoftAuditDbContextOptionsBuilderExtensions.UseSoftAudit(DbContextOptionsBuilder, IServiceProvider)"/>.
/// </summary>
/// <remarks>
/// Contexts derived from <c>AuditableDbContext</c> already apply the rules, so the interceptor skips them.
/// </remarks>
public sealed class SoftAuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUserProvider? _currentUserProvider;
    private readonly ITimeProvider? _timeProvider;

    /// <summary>Creates the interceptor.</summary>
    /// <param name="currentUserProvider">Source of the user id; user fields stay <see langword="null"/> when absent.</param>
    /// <param name="timeProvider">Source of the time; <see cref="DateTime.UtcNow"/> when absent.</param>
    public SoftAuditSaveChangesInterceptor(
        ICurrentUserProvider? currentUserProvider = null,
        ITimeProvider? timeProvider = null)
    {
        _currentUserProvider = currentUserProvider;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Apply(DbContext? context)
    {
        if (context is null or IAppliesSoftAuditRules)
            return;

        SoftAuditRules.Apply(
            context,
            _currentUserProvider?.GetCurrentUserId(),
            _timeProvider?.UtcNow ?? DateTime.UtcNow);
    }
}
