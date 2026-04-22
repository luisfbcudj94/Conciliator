using Newtonsoft.Json;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Entities;

public class ReconciliationJob
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("sourceFileId")]
    public string SourceFileId { get; set; } = string.Empty;

    [JsonProperty("targetFileId")]
    public string TargetFileId { get; set; } = string.Empty;

    [JsonProperty("sourceFileName")]
    public string SourceFileName { get; set; } = string.Empty;

    [JsonProperty("targetFileName")]
    public string TargetFileName { get; set; } = string.Empty;

    [JsonProperty("status")]
    public JobStatus Status { get; set; } = JobStatus.Queued;

    [JsonProperty("progress")]
    public double Progress { get; set; }

    [JsonProperty("totalChunks")]
    public int TotalChunks { get; set; }

    [JsonProperty("processedChunks")]
    public int ProcessedChunks { get; set; }

    [JsonProperty("totalSourceRecords")]
    public int TotalSourceRecords { get; set; }

    [JsonProperty("totalTargetRecords")]
    public int TotalTargetRecords { get; set; }

    [JsonProperty("matchedCount")]
    public int MatchedCount { get; set; }

    [JsonProperty("unmatchedCount")]
    public int UnmatchedCount { get; set; }

    [JsonProperty("partialMatchCount")]
    public int PartialMatchCount { get; set; }

    [JsonProperty("matchResultRunId")]
    public string? MatchResultRunId { get; set; }

    [JsonProperty("processingTimeMs")]
    public long ProcessingTimeMs { get; set; }

    [JsonProperty("error")]
    public string? Error { get; set; }

    [JsonProperty("ruleIds")]
    public List<string> RuleIds { get; set; } = [];

    [JsonProperty("columnMappings")]
    public List<ColumnMapping> ColumnMappings { get; set; } = [];

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("completedAt")]
    public DateTime? CompletedAt { get; set; }
}

public class ColumnMapping
{
    [JsonProperty("sourceColumn")]
    public string SourceColumn { get; set; } = string.Empty;

    [JsonProperty("targetColumn")]
    public string TargetColumn { get; set; } = string.Empty;

    /// <summary>"key" for join/match fields, "compare" for post-match comparison fields.</summary>
    [JsonProperty("purpose")]
    public string Purpose { get; set; } = "key";
}
