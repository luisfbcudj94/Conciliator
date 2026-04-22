using Newtonsoft.Json;
using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Entities;

/// <summary>
/// A reusable reconciliation playbook — saved combination of column mappings,
/// rule IDs, and source/target file patterns. Allows "one-click" repeat reconciliations.
/// </summary>
public class Playbook
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("description")]
    public string? Description { get; set; }

    [JsonProperty("ruleIds")]
    public List<string> RuleIds { get; set; } = [];

    [JsonProperty("columnMappings")]
    public List<ColumnMapping> ColumnMappings { get; set; } = [];

    [JsonProperty("sourceFilePattern")]
    public string? SourceFilePattern { get; set; }

    [JsonProperty("targetFilePattern")]
    public string? TargetFilePattern { get; set; }

    [JsonProperty("lastUsedAt")]
    public DateTime? LastUsedAt { get; set; }

    [JsonProperty("usageCount")]
    public int UsageCount { get; set; }

    [JsonProperty("createdBy")]
    public string CreatedBy { get; set; } = string.Empty;

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
