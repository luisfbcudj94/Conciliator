using Conciliator.Domain.ValueObjects;

namespace Conciliator.Application.Common;

/// <summary>
/// Provides the authenticated tenant and user context for the current request.
/// Populated by auth middleware and injected into handlers/repositories.
/// </summary>
public interface ITenantContext
{
    string TenantId { get; }
    string UserId { get; }
    string Email { get; }
    UserRole Role { get; }
    PlanTier Plan { get; }
    bool IsAuthenticated { get; }
}
