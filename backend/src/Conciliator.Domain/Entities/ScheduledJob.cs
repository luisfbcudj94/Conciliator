using Newtonsoft.Json;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Entities;

/// <summary>
/// Scheduled reconciliation job. Runs on a cron schedule, automatically
/// re-uploading from configured source/target and running with saved rules.
/// </summary>
public class ScheduledJob
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Cron expression (e.g., "0 8 * * 1" = every Monday at 8am UTC).</summary>
    [JsonProperty("cronExpression")]
    public string CronExpression { get; set; } = string.Empty;

    [JsonProperty("timezone")]
    public string Timezone { get; set; } = "UTC";

    [JsonProperty("sourceConfig")]
    public ScheduleSourceConfig SourceConfig { get; set; } = new();

    [JsonProperty("targetConfig")]
    public ScheduleSourceConfig TargetConfig { get; set; } = new();

    [JsonProperty("ruleIds")]
    public List<string> RuleIds { get; set; } = [];

    [JsonProperty("columnMappings")]
    public List<ColumnMapping> ColumnMappings { get; set; } = [];

    [JsonProperty("isActive")]
    public bool IsActive { get; set; } = true;

    [JsonProperty("lastRunAt")]
    public DateTime? LastRunAt { get; set; }

    [JsonProperty("lastRunJobId")]
    public string? LastRunJobId { get; set; }

    [JsonProperty("lastRunStatus")]
    public JobStatus? LastRunStatus { get; set; }

    [JsonProperty("nextRunAt")]
    public DateTime? NextRunAt { get; set; }

    [JsonProperty("runCount")]
    public int RunCount { get; set; }

    [JsonProperty("createdBy")]
    public string CreatedBy { get; set; } = string.Empty;

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Defines where to fetch a file for scheduled reconciliation.
/// For Phase 3 MVP: only "last-uploaded" source type (reuse most recent file).
/// Phase 4 will add SFTP, S3, URL, and database sources.
/// </summary>
public class ScheduleSourceConfig
{
    [JsonProperty("sourceType")]
    public string SourceType { get; set; } = "last-uploaded";

    [JsonProperty("fileId")]
    public string? FileId { get; set; }

    [JsonProperty("containerName")]
    public string? ContainerName { get; set; }

    // Future: SFTP host/path, S3 bucket/key, HTTP URL, SQL query
    [JsonProperty("connectionString")]
    public string? ConnectionString { get; set; }

    [JsonProperty("path")]
    public string? Path { get; set; }
}
