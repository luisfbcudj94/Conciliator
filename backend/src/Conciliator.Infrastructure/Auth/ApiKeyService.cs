using System.Security.Cryptography;
using System.Text;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using Microsoft.Extensions.Logging;
using Conciliator.Domain.Entities;
using Conciliator.Infrastructure.CosmosDb;

namespace Conciliator.Infrastructure.Auth;

/// <summary>
/// Manages API key lifecycle: generation, validation, rotation, and revocation.
/// Keys are stored as SHA-256 hashes — the raw key is only returned once at creation.
/// Key format: conc_live_[32 random hex chars]
/// </summary>
public sealed class ApiKeyService
{
    private const string KeyPrefix = "conc_live_";

    private readonly CosmosDbContext _cosmos;
    private readonly ILogger<ApiKeyService> _logger;

    public ApiKeyService(CosmosDbContext cosmos, ILogger<ApiKeyService> logger)
    {
        _cosmos = cosmos;
        _logger = logger;
    }

    /// <summary>
    /// Creates a new API key. Returns the raw key string only once.
    /// The raw key is NOT stored — only its SHA-256 hash.
    /// </summary>
    public async Task<(ApiKey Entity, string RawKey)> CreateAsync(
        string tenantId, string name, List<string>? permissions = null, string? createdBy = null,
        DateTime? expiresAt = null, CancellationToken ct = default)
    {
        var rawKey = GenerateRawKey();
        var hash = HashKey(rawKey);

        var entity = new ApiKey
        {
            TenantId = tenantId,
            Name = name,
            KeyPreview = $"{rawKey[..12]}...{rawKey[^4..]}",
            KeyHash = hash,
            Permissions = permissions ?? ["read"],
            CreatedBy = createdBy ?? string.Empty,
            ExpiresAt = expiresAt,
        };

        var container = await _cosmos.GetContainerAsync("api-keys");
        await container.CreateItemAsync(entity, new PartitionKey(tenantId), cancellationToken: ct);

        _logger.LogInformation("API key '{Name}' created for tenant {TenantId}", name, tenantId);
        return (entity, rawKey);
    }

    /// <summary>Validates a raw API key and returns the matching entity if valid.</summary>
    public async Task<ApiKey?> ValidateAsync(string rawKey, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(rawKey) || !rawKey.StartsWith(KeyPrefix))
            return null;

        var hash = HashKey(rawKey);

        var container = await _cosmos.GetContainerAsync("api-keys");
        var query = container.GetItemLinqQueryable<ApiKey>()
            .Where(k => k.KeyHash == hash && k.IsActive);

        var iterator = query.ToFeedIterator();
        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            var key = response.FirstOrDefault();
            if (key is null) continue;

            // Check expiration
            if (key.ExpiresAt.HasValue && key.ExpiresAt.Value < DateTime.UtcNow)
                return null;

            // Update last used timestamp (fire-and-forget)
            _ = UpdateLastUsedAsync(container, key);

            return key;
        }

        return null;
    }

    public async Task<List<ApiKey>> ListAsync(string tenantId, CancellationToken ct = default)
    {
        var container = await _cosmos.GetContainerAsync("api-keys");
        var query = container.GetItemLinqQueryable<ApiKey>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(tenantId) })
            .Where(k => k.TenantId == tenantId)
            .OrderByDescending(k => k.CreatedAt);

        var iterator = query.ToFeedIterator();
        var results = new List<ApiKey>();
        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        return results;
    }

    public async Task RevokeAsync(string tenantId, string keyId, CancellationToken ct = default)
    {
        var container = await _cosmos.GetContainerAsync("api-keys");
        try
        {
            var response = await container.ReadItemAsync<ApiKey>(keyId, new PartitionKey(tenantId), cancellationToken: ct);
            var key = response.Resource;
            key.IsActive = false;
            await container.UpsertItemAsync(key, new PartitionKey(tenantId), cancellationToken: ct);
            _logger.LogInformation("API key '{Name}' revoked for tenant {TenantId}", key.Name, tenantId);
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // Already deleted or doesn't exist
        }
    }

    private static string GenerateRawKey()
    {
        var bytes = RandomNumberGenerator.GetBytes(16);
        return KeyPrefix + BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    }

    private static string HashKey(string rawKey)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    }

    private async Task UpdateLastUsedAsync(Container container, ApiKey key)
    {
        try
        {
            key.LastUsedAt = DateTime.UtcNow;
            await container.UpsertItemAsync(key, new PartitionKey(key.TenantId));
        }
        catch { /* best effort */ }
    }
}
