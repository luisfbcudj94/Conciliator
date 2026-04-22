using Newtonsoft.Json;

namespace Conciliator.Domain.Entities;

/// <summary>
/// Webhook configuration for a tenant. When events occur (job completed, threshold alert),
/// the system sends an HTTP POST to the configured URL with the event payload.
/// </summary>
public class WebhookConfig
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("url")]
    public string Url { get; set; } = string.Empty;

    [JsonProperty("secret")]
    public string? Secret { get; set; }

    [JsonProperty("events")]
    public List<string> Events { get; set; } = [];

    [JsonProperty("isActive")]
    public bool IsActive { get; set; } = true;

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Known event types.</summary>
    public static class EventTypes
    {
        public const string JobCompleted = "job.completed";
        public const string JobFailed = "job.failed";
        public const string MatchRateAlert = "match_rate.alert";
        public const string ExportReady = "export.ready";
    }
}

/// <summary>
/// Notification preferences for a tenant. Controls email alerts.
/// </summary>
public class NotificationPreferences
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("emailOnJobComplete")]
    public bool EmailOnJobComplete { get; set; } = true;

    [JsonProperty("emailOnJobFailed")]
    public bool EmailOnJobFailed { get; set; } = true;

    [JsonProperty("matchRateThreshold")]
    public double? MatchRateThreshold { get; set; }

    [JsonProperty("notificationEmails")]
    public List<string> NotificationEmails { get; set; } = [];

    [JsonProperty("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
