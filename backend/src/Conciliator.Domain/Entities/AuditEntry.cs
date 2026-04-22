using Newtonsoft.Json;

namespace Conciliator.Domain.Entities;

/// <summary>
/// Immutable audit log entry. Every significant action is recorded here
/// for compliance and traceability. Partition key is /tenantId.
/// </summary>
public class AuditEntry
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonProperty("userEmail")]
    public string UserEmail { get; set; } = string.Empty;

    [JsonProperty("action")]
    public string Action { get; set; } = string.Empty;

    [JsonProperty("resourceType")]
    public string ResourceType { get; set; } = string.Empty;

    [JsonProperty("resourceId")]
    public string? ResourceId { get; set; }

    [JsonProperty("details")]
    public string? Details { get; set; }

    [JsonProperty("ipAddress")]
    public string? IpAddress { get; set; }

    [JsonProperty("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>Known actions for type safety at call sites.</summary>
    public static class Actions
    {
        public const string FileUploaded = "file.uploaded";
        public const string RuleCreated = "rule.created";
        public const string RuleUpdated = "rule.updated";
        public const string RuleDeleted = "rule.deleted";
        public const string JobStarted = "job.started";
        public const string JobCompleted = "job.completed";
        public const string JobFailed = "job.failed";
        public const string JobCanceled = "job.canceled";
        public const string ExportDownloaded = "export.downloaded";
        public const string TemplateApplied = "template.applied";
        public const string UserInvited = "user.invited";
        public const string UserRemoved = "user.removed";
        public const string PlanChanged = "plan.changed";
        public const string WebhookCreated = "webhook.created";
        public const string WebhookDeleted = "webhook.deleted";
        public const string SettingsUpdated = "settings.updated";
        public const string ApiKeyCreated = "apikey.created";
        public const string ApiKeyRevoked = "apikey.revoked";
    }
}
