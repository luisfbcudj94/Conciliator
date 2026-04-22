using Newtonsoft.Json;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Entities;

public class MatchRecord
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("jobId")]
    public string JobId { get; set; } = string.Empty;

    [JsonProperty("sourceRecordId")]
    public string SourceRecordId { get; set; } = string.Empty;

    [JsonProperty("targetRecordId")]
    public string? TargetRecordId { get; set; }

    [JsonProperty("status")]
    public MatchStatus Status { get; set; }

    [JsonProperty("score")]
    public decimal Score { get; set; }

    [JsonProperty("sourceRecord")]
    public Dictionary<string, object?> SourceRecord { get; set; } = new();

    [JsonProperty("targetRecord")]
    public Dictionary<string, object?>? TargetRecord { get; set; }

    [JsonProperty("fieldMatches")]
    public List<FieldMatch> FieldMatches { get; set; } = [];

    [JsonProperty("appliedRules")]
    public List<string> AppliedRules { get; set; } = [];

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class FieldMatch
{
    [JsonProperty("fieldName")]
    public string FieldName { get; set; } = string.Empty;

    [JsonProperty("sourceValue")]
    public object? SourceValue { get; set; }

    [JsonProperty("targetValue")]
    public object? TargetValue { get; set; }

    [JsonProperty("isMatch")]
    public bool IsMatch { get; set; }

    [JsonProperty("confidence")]
    public decimal Confidence { get; set; }

    [JsonProperty("transformationApplied")]
    public string? TransformationApplied { get; set; }
}
