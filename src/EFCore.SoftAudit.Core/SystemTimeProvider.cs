using EFCore.SoftAudit.Interfaces;

namespace EFCore.SoftAudit;

/// <summary>
/// Default <see cref="ITimeProvider"/>, backed by <see cref="TimeProvider"/>.
/// </summary>
public class SystemTimeProvider : ITimeProvider
{
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates a provider that uses <see cref="TimeProvider.System"/>.</summary>
    public SystemTimeProvider() : this(null)
    {
    }

    /// <summary>Creates a provider backed by the given <see cref="TimeProvider"/>.</summary>
    /// <param name="timeProvider">The time source; <see cref="TimeProvider.System"/> when <see langword="null"/>.</param>
    public SystemTimeProvider(TimeProvider? timeProvider)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;
}
