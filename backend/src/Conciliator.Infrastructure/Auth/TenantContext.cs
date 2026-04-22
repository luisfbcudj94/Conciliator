using Conciliator.Application.Common;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Infrastructure.Auth;

/// <summary>
/// Scoped service populated by auth middleware on each request.
/// Holds the current tenant/user context extracted from JWT claims.
/// </summary>
public sealed class TenantContext : ITenantContext
{
    public string TenantId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Viewer;
    public PlanTier Plan { get; set; } = PlanTier.Starter;
    public bool IsAuthenticated { get; set; }
}
