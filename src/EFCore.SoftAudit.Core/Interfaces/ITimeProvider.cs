namespace EFCore.SoftAudit.Interfaces;

/// <summary>
/// Supplies the current UTC time for audit and soft-delete timestamps.
/// </summary>
/// <remarks>
/// The default implementation, <see cref="SystemTimeProvider"/>, wraps <see cref="System.TimeProvider"/>,
/// so registering a <see cref="System.TimeProvider"/> (for example <c>FakeTimeProvider</c> in tests) is usually enough.
/// </remarks>
public interface ITimeProvider
{
    /// <summary>The current time in UTC.</summary>
    DateTime UtcNow { get; }
}
