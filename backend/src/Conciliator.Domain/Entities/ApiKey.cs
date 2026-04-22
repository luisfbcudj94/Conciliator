using Newtonsoft.Json;

namespace Conciliator.Domain.Entities;

/// <summary>
/// API key for programmatic access. Hashed secret stored — never the raw key.
/// Partition key is /tenantId.
/// </summary>
public class ApiKey
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Only the first/last 4 chars stored for display (e.g., "conc_...a1b2").</summary>
    [JsonProperty("keyPreview")]
    public string KeyPreview { get; set; } = string.Empty;

    /// <summary>SHA-256 hash of the full key. Never store the raw key.</summary>
    [JsonProperty("keyHash")]
    public string KeyHash { get; set; } = string.Empty;

    [JsonProperty("permissions")]
    public List<string> Permissions { get; set; } = ["read"];

    [JsonProperty("rateLimitPerMinute")]
    public int RateLimitPerMinute { get; set; } = 60;

    [JsonProperty("lastUsedAt")]
    public DateTime? LastUsedAt { get; set; }

    [JsonProperty("expiresAt")]
    public DateTime? ExpiresAt { get; set; }

    [JsonProperty("isActive")]
    public bool IsActive { get; set; } = true;

    [JsonProperty("createdBy")]
    public string CreatedBy { get; set; } = string.Empty;

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public static class KnownPermissions
    {
        public const string Read = "read";
        public const string Write = "write";
        public const string Export = "export";
        public const string Admin = "admin";
    }
}
