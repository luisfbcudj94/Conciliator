using Newtonsoft.Json;

namespace Conciliator.Domain.Entities;

public class UsageRecord
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Format: yyyy-MM (e.g., "2026-04")</summary>
    [JsonProperty("period")]
    public string Period { get; set; } = string.Empty;

    [JsonProperty("rowsProcessed")]
    public long RowsProcessed { get; set; }

    [JsonProperty("filesUploaded")]
    public int FilesUploaded { get; set; }

    [JsonProperty("jobsRun")]
    public int JobsRun { get; set; }

    [JsonProperty("storageBytesUsed")]
    public long StorageBytesUsed { get; set; }

    [JsonProperty("activeJobCount")]
    public int ActiveJobCount { get; set; }

    [JsonProperty("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public static string BuildId(string tenantId, string period) => $"{tenantId}:{period}";
    public static string CurrentPeriod() => DateTime.UtcNow.ToString("yyyy-MM");
}
