using Newtonsoft.Json;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Entities;

public class ReconciliationRule
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("sourceField")]
    public string SourceField { get; set; } = string.Empty;

    [JsonProperty("targetField")]
    public string TargetField { get; set; } = string.Empty;

    [JsonProperty("matchType")]
    public ValueObjects.MatchType MatchType { get; set; } = ValueObjects.MatchType.Exact;

    [JsonProperty("tolerance")]
    public decimal? Tolerance { get; set; }

    [JsonProperty("pattern")]
    public string? Pattern { get; set; }

    [JsonProperty("transformations")]
    public List<TransformationConfig> Transformations { get; set; } = [];

    [JsonProperty("exclusions")]
    public List<ExclusionConfig> Exclusions { get; set; } = [];

    [JsonProperty("priority")]
    public int Priority { get; set; }

    [JsonProperty("isActive")]
    public bool IsActive { get; set; } = true;

    /// <summary>"key" for join/match rules, "compare" for post-match comparison rules.</summary>
    [JsonProperty("purpose")]
    public string Purpose { get; set; } = "key";

    [JsonProperty("caseInsensitive")]
    public bool CaseInsensitive { get; set; }

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class TransformationConfig
{
    [JsonProperty("type")]
    public TransformationType Type { get; set; }

    [JsonProperty("parameters")]
    public Dictionary<string, string>? Parameters { get; set; }
}

public class ExclusionConfig
{
    [JsonProperty("field")]
    public string Field { get; set; } = string.Empty;

    [JsonProperty("values")]
    public List<string> Values { get; set; } = [];

    [JsonProperty("pattern")]
    public string? Pattern { get; set; }
}
