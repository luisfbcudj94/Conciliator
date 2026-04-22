using Newtonsoft.Json;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Entities;

public class Tenant
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("plan")]
    public PlanTier Plan { get; set; } = PlanTier.Starter;

    [JsonProperty("subscriptionStatus")]
    public SubscriptionStatus SubscriptionStatus { get; set; } = SubscriptionStatus.Trialing;

    [JsonProperty("stripeCustomerId")]
    public string? StripeCustomerId { get; set; }

    [JsonProperty("stripeSubscriptionId")]
    public string? StripeSubscriptionId { get; set; }

    [JsonProperty("trialEndsAt")]
    public DateTime? TrialEndsAt { get; set; }

    [JsonProperty("ownerUserId")]
    public string OwnerUserId { get; set; } = string.Empty;

    [JsonProperty("ownerEmail")]
    public string OwnerEmail { get; set; } = string.Empty;

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
