using System.Runtime.CompilerServices;
using EFCore.SoftAudit;
using EFCore.SoftAudit.Interfaces;

// These types moved to EFCore.SoftAudit.Core in 1.3.0. The forwards keep code compiled
// against EFCore.SoftAudit 1.2.x working without recompilation.
[assembly: TypeForwardedTo(typeof(IAuditable))]
[assembly: TypeForwardedTo(typeof(ISoftDeletable))]
[assembly: TypeForwardedTo(typeof(ICurrentUserProvider))]
[assembly: TypeForwardedTo(typeof(ITimeProvider))]
[assembly: TypeForwardedTo(typeof(SystemTimeProvider))]
[assembly: TypeForwardedTo(typeof(SoftDeleteQueryableExtensions))]
